using BocciaCoaching.Data;
using Payment = BocciaCoaching.Models.Entities.Payment;
using StripeEvent = Stripe.Event;
using Microsoft.EntityFrameworkCore;
using Stripe;
using Stripe.Checkout;
using AppSubscription = BocciaCoaching.Models.Entities.Subscription;
using StripeSubscription = Stripe.Subscription;

namespace BocciaCoaching.Services.Payments
{
    public interface IStripeWebhookProcessor
    {
        /// <summary>
        /// Procesa un evento de Stripe. Devuelve <c>false</c> si debe reintentarse (Stripe
        /// vuelve a enviar el evento cuando la API responde con error).
        /// </summary>
        Task<bool> ProcessAsync(StripeEvent stripeEvent, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Sincroniza las suscripciones y pagos locales con los eventos de Stripe. Todos los
    /// manejadores son idempotentes (Stripe puede enviar un evento más de una vez):
    /// <list type="bullet">
    /// <item><c>checkout.session.completed</c>: crea la suscripción de pago del usuario.</item>
    /// <item><c>invoice.paid</c>: registra el pago y la próxima renovación.</item>
    /// <item><c>invoice.payment_failed</c>: registra el pago fallido y marca la suscripción en mora.</item>
    /// <item><c>customer.subscription.updated</c> / <c>deleted</c>: estado, cambio de plan y cancelación.</item>
    /// <item><c>charge.refunded</c>: registra reembolsos.</item>
    /// </list>
    /// </summary>
    public sealed class StripeWebhookProcessor(ApplicationDbContext context, ILogger<StripeWebhookProcessor> logger) : IStripeWebhookProcessor
    {
        public async Task<bool> ProcessAsync(StripeEvent stripeEvent, CancellationToken ct = default)
        {
            switch (stripeEvent.Type)
            {
                case "checkout.session.completed":
                    return await OnCheckoutCompletedAsync((Session)stripeEvent.Data.Object, ct);
                case "invoice.paid":
                case "invoice.payment_succeeded":
                    return await OnInvoiceAsync((Invoice)stripeEvent.Data.Object, succeeded: true, ct);
                case "invoice.payment_failed":
                    return await OnInvoiceAsync((Invoice)stripeEvent.Data.Object, succeeded: false, ct);
                case "customer.subscription.updated":
                case "customer.subscription.deleted":
                    return await OnSubscriptionChangedAsync((StripeSubscription)stripeEvent.Data.Object,
                        deleted: stripeEvent.Type == "customer.subscription.deleted", ct);
                case "charge.refunded":
                    return await OnChargeRefundedAsync((Charge)stripeEvent.Data.Object, ct);
                default:
                    logger.LogDebug("Evento de Stripe ignorado: {Type}", stripeEvent.Type);
                    return true;
            }
        }

        // ── checkout.session.completed ───────────────────────────────────

        private async Task<bool> OnCheckoutCompletedAsync(Session session, CancellationToken ct)
        {
            if (session.Mode != "subscription" || string.IsNullOrEmpty(session.SubscriptionId))
                return true;

            if (await context.Subscriptions.AnyAsync(s => s.StripeSubscriptionId == session.SubscriptionId, ct))
                return true; // ya procesado

            var meta = session.Metadata ?? new Dictionary<string, string>();
            if (!Guid.TryParse(meta.GetValueOrDefault("userId") ?? session.ClientReferenceId, out var userId) ||
                !Guid.TryParse(meta.GetValueOrDefault("planId"), out var planId))
            {
                logger.LogWarning("Checkout {Session} sin userId/planId en metadata; no se puede asociar.", session.Id);
                return true;
            }

            if (!await context.Users.AnyAsync(u => u.UserId == userId, ct) ||
                !await context.SubscriptionTypes.AnyAsync(p => p.SubscriptionTypeId == planId, ct))
            {
                logger.LogWarning("Checkout {Session}: usuario o plan inexistente ({User}, {Plan}).", session.Id, userId, planId);
                return true;
            }

            var now = DateTime.UtcNow;
            var previous = await context.Subscriptions
                .Where(s => s.UserId == userId && (s.Status == "active" || s.Status == "trialing" || s.Status == "past_due"))
                .ToListAsync(ct);
            foreach (var p in previous)
            {
                p.Status = "canceled";
                p.CanceledAt = now;
                p.EndDate ??= now;
                p.Notes = (p.Notes is null ? "" : p.Notes + " | ") + "Reemplazada por una suscripción pagada en Stripe.";
                p.UpdatedAt = now;
            }

            context.Subscriptions.Add(new AppSubscription
            {
                UserId = userId,
                SubscriptionTypeId = planId,
                StripeSubscriptionId = session.SubscriptionId,
                StripeCustomerId = session.CustomerId,
                Status = "active",
                StartDate = now,
                IsAnnual = meta.GetValueOrDefault("annual") == "true",
                PricePaidInCents = session.AmountTotal is { } total ? (int)total : null,
                Currency = (session.Currency ?? "usd").ToUpperInvariant(),
                Notes = "Suscripción pagada con Stripe Checkout.",
                CreatedAt = now
            });

            await context.SaveChangesAsync(ct);
            logger.LogInformation("Suscripción de Stripe {Sub} creada para el usuario {User}.", session.SubscriptionId, userId);
            return true;
        }

        // ── invoice.paid / invoice.payment_failed ────────────────────────

        private async Task<bool> OnInvoiceAsync(Invoice invoice, bool succeeded, CancellationToken ct)
        {
            if (string.IsNullOrEmpty(invoice.SubscriptionId))
                return true;

            var subscription = await context.Subscriptions
                .FirstOrDefaultAsync(s => s.StripeSubscriptionId == invoice.SubscriptionId, ct);
            if (subscription is null)
            {
                // Puede llegar antes que checkout.session.completed: se pide a Stripe que reintente.
                logger.LogInformation("Factura {Invoice}: la suscripción {Sub} aún no existe; se reintentará.", invoice.Id, invoice.SubscriptionId);
                return false;
            }

            var now = DateTime.UtcNow;
            var payment = await context.Payments.FirstOrDefaultAsync(p => p.StripeInvoiceId == invoice.Id, ct);
            if (payment is null)
            {
                payment = new Payment
                {
                    SubscriptionId = subscription.SubscriptionId,
                    UserId = subscription.UserId,
                    StripeInvoiceId = invoice.Id,
                    CreatedAt = now
                };
                context.Payments.Add(payment);
            }

            payment.StripePaymentIntentId = invoice.PaymentIntentId;
            payment.AmountInCents = (int)(succeeded ? invoice.AmountPaid : invoice.AmountDue);
            payment.Currency = (invoice.Currency ?? "usd").ToUpperInvariant();
            payment.PaymentDate = invoice.Created;
            payment.ReceiptNumber = invoice.Number;
            payment.Description = invoice.BillingReason switch
            {
                "subscription_create" => "Primer pago de la suscripción",
                "subscription_cycle" => "Renovación",
                "subscription_update" => "Cambio de plan",
                _ => "Pago de suscripción"
            };
            payment.UpdatedAt = now;

            if (succeeded)
            {
                // Un pago fallido que luego se cobra pasa a exitoso.
                if (payment.Status != "refunded") payment.Status = "succeeded";
                payment.ProcessedAt = now;
                payment.FailureReason = null;
                payment.FailureCode = null;

                var periodEnd = invoice.Lines?.Data?.Select(l => l.Period?.End).Where(e => e.HasValue).Max();
                if (periodEnd is { } end && end > DateTime.UnixEpoch) subscription.NextRenewalDate = end;
                if (subscription.Status is "past_due" or "incomplete" or "unpaid") subscription.Status = "active";
            }
            else if (payment.Status != "succeeded")
            {
                payment.Status = "failed";
                payment.FailureReason = $"El cobro fue rechazado (intento {invoice.AttemptCount}).";
                subscription.Status = "past_due";
            }

            subscription.UpdatedAt = now;
            await context.SaveChangesAsync(ct);
            return true;
        }

        // ── customer.subscription.updated / deleted ──────────────────────

        private async Task<bool> OnSubscriptionChangedAsync(StripeSubscription stripeSub, bool deleted, CancellationToken ct)
        {
            var subscription = await context.Subscriptions
                .FirstOrDefaultAsync(s => s.StripeSubscriptionId == stripeSub.Id, ct);
            if (subscription is null)
                return !deleted; // si se borra antes de existir, que Stripe reintente

            var now = DateTime.UtcNow;
            subscription.Status = deleted ? "canceled" : MapStatus(stripeSub.Status);
            subscription.StripeCustomerId ??= stripeSub.CustomerId;
            if (stripeSub.CurrentPeriodEnd > DateTime.UnixEpoch)
                subscription.NextRenewalDate = stripeSub.CurrentPeriodEnd;
            subscription.IsTrial = stripeSub.Status == "trialing";
            subscription.TrialEndDate = stripeSub.TrialEnd;

            if (stripeSub.CancelAtPeriodEnd)
                subscription.EndDate = stripeSub.CurrentPeriodEnd;
            if (deleted)
            {
                subscription.CanceledAt = stripeSub.CanceledAt ?? now;
                subscription.EndDate = stripeSub.EndedAt ?? now;
            }

            // Cambio de plan desde el portal de Stripe: se busca el plan por el precio.
            var priceId = stripeSub.Items?.Data?.FirstOrDefault()?.Price?.Id;
            if (!string.IsNullOrEmpty(priceId))
            {
                var plan = await context.SubscriptionTypes.AsNoTracking()
                    .Where(p => p.StripeMonthlyPriceId == priceId || p.StripeAnnualPriceId == priceId)
                    .Select(p => new { p.SubscriptionTypeId, Annual = p.StripeAnnualPriceId == priceId })
                    .FirstOrDefaultAsync(ct);
                if (plan is not null)
                {
                    subscription.SubscriptionTypeId = plan.SubscriptionTypeId;
                    subscription.IsAnnual = plan.Annual;
                }
            }

            subscription.UpdatedAt = now;

            // Al terminar una suscripción de pago, el usuario vuelve al plan por defecto (Free).
            if (deleted && !await context.Subscriptions.AnyAsync(s =>
                    s.UserId == subscription.UserId && s.SubscriptionId != subscription.SubscriptionId && s.Status == "active", ct))
            {
                var roleIds = await context.UserRoles.AsNoTracking()
                    .Where(r => r.UserId == subscription.UserId).Select(r => r.RolId).ToListAsync(ct);
                var freePlanId = await BocciaCoaching.Services.Features.PlanAudience
                    .Defaults(context, BocciaCoaching.Services.Features.PlanAudience.MainRole(roleIds))
                    .Select(p => (Guid?)p.SubscriptionTypeId)
                    .FirstOrDefaultAsync(ct);
                if (freePlanId is { } free)
                {
                    context.Subscriptions.Add(new AppSubscription
                    {
                        UserId = subscription.UserId,
                        SubscriptionTypeId = free,
                        Status = "active",
                        StartDate = now,
                        Currency = subscription.Currency,
                        Notes = "Plan por defecto tras cancelar la suscripción de Stripe.",
                        CreatedAt = now
                    });
                }
            }

            await context.SaveChangesAsync(ct);
            return true;
        }

        private static string MapStatus(string? stripeStatus) => stripeStatus switch
        {
            "active" => "active",
            "trialing" => "active",
            "past_due" => "past_due",
            "unpaid" => "unpaid",
            "canceled" => "canceled",
            "incomplete" => "incomplete",
            "incomplete_expired" => "canceled",
            "paused" => "paused",
            _ => stripeStatus ?? "active"
        };

        // ── charge.refunded ──────────────────────────────────────────────

        private async Task<bool> OnChargeRefundedAsync(Charge charge, CancellationToken ct)
        {
            if (string.IsNullOrEmpty(charge.PaymentIntentId))
                return true;

            var payment = await context.Payments.FirstOrDefaultAsync(p => p.StripePaymentIntentId == charge.PaymentIntentId, ct);
            if (payment is null)
            {
                logger.LogInformation("Reembolso del cargo {Charge}: no hay pago local con ese PaymentIntent.", charge.Id);
                return true;
            }

            var now = DateTime.UtcNow;
            payment.RefundedAmountInCents = (int)charge.AmountRefunded;
            payment.RefundedAt ??= now;
            if (charge.Refunded) payment.Status = "refunded";
            payment.UpdatedAt = now;
            await context.SaveChangesAsync(ct);
            return true;
        }
    }
}
