using BocciaCoaching.Data;
using BocciaCoaching.Models.Configuration;
using User = BocciaCoaching.Models.Entities.User;
using SubscriptionType = BocciaCoaching.Models.Entities.SubscriptionType;
using StripeEvent = Stripe.Event;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Stripe;
using Stripe.Checkout;

namespace BocciaCoaching.Services.Payments
{
    /// <summary>ES: Estado de la configuración de Stripe (sin exponer las claves).</summary>
    public sealed class StripeStatusDto
    {
        public bool Configured { get; set; }
        public bool LiveMode { get; set; }
        public bool HasPublishableKey { get; set; }
        public bool HasWebhookSecret { get; set; }
        public string Currency { get; set; } = "USD";
        public string WebhookPath { get; set; } = "/api/v1/payments/stripe/webhook";
        public int PlansTotal { get; set; }
        public int PlansSynced { get; set; }
        public List<string> PendingSteps { get; set; } = new();
    }

    public sealed class StripeSyncResultDto
    {
        public int ProductsCreated { get; set; }
        public int PricesCreated { get; set; }
        public int PlansSkipped { get; set; }
        public List<string> Messages { get; set; } = new();
    }

    public interface IStripeGateway
    {
        bool IsConfigured { get; }
        StripeSettings Settings { get; }
        Task<StripeStatusDto> GetStatusAsync(CancellationToken ct = default);
        Task<Session> CreateCheckoutSessionAsync(User user, SubscriptionType plan, bool annual, string? existingCustomerId, CancellationToken ct = default);
        Task<Stripe.BillingPortal.Session> CreatePortalSessionAsync(string customerId, CancellationToken ct = default);
        Task<StripeSyncResultDto> SyncPlansAsync(CancellationToken ct = default);
        StripeEvent ConstructEvent(string json, string signatureHeader);
    }

    /// <summary>
    /// ES: Acceso a Stripe (Checkout, portal de facturación, productos y precios, webhooks).
    /// Usa la configuración <c>StripeSettings</c>; si la clave secreta no está configurada
    /// (<c>sk_test_...</c> o <c>sk_live_...</c>) todas las operaciones responden con un error claro.
    /// </summary>
    public sealed class StripeGateway(IOptions<StripeSettings> options, ApplicationDbContext context) : IStripeGateway
    {
        public StripeSettings Settings { get; } = options.Value;

        public bool IsConfigured =>
            Settings.SecretKey.StartsWith("sk_test_", StringComparison.Ordinal) ||
            Settings.SecretKey.StartsWith("sk_live_", StringComparison.Ordinal) ||
            Settings.SecretKey.StartsWith("rk_", StringComparison.Ordinal);

        private StripeClient Client()
        {
            if (!IsConfigured)
                throw new InvalidOperationException("Stripe no está configurado: falta StripeSettings:SecretKey.");
            return new StripeClient(Settings.SecretKey);
        }

        public async Task<StripeStatusDto> GetStatusAsync(CancellationToken ct = default)
        {
            var paidPlans = await context.SubscriptionTypes.AsNoTracking()
                .Where(p => p.IsActive && p.PriceInCents > 0)
                .Select(p => new { p.StripeProductId, p.StripeMonthlyPriceId, p.StripeAnnualPriceId, p.AnnualPriceInCents })
                .ToListAsync(ct);

            var status = new StripeStatusDto
            {
                Configured = IsConfigured,
                LiveMode = Settings.SecretKey.StartsWith("sk_live_", StringComparison.Ordinal),
                HasPublishableKey = Settings.PublishableKey.StartsWith("pk_", StringComparison.Ordinal),
                HasWebhookSecret = Settings.WebhookSecret.StartsWith("whsec_", StringComparison.Ordinal)
                                   && Settings.WebhookSecret.Length > 12,
                Currency = Settings.Currency,
                PlansTotal = paidPlans.Count,
                PlansSynced = paidPlans.Count(p => !string.IsNullOrEmpty(p.StripeProductId)
                                                   && !string.IsNullOrEmpty(p.StripeMonthlyPriceId)
                                                   && (p.AnnualPriceInCents is null or <= 0 || !string.IsNullOrEmpty(p.StripeAnnualPriceId)))
            };

            if (!status.Configured)
                status.PendingSteps.Add("Configura StripeSettings:SecretKey con la clave secreta (sk_test_… o sk_live_…).");
            if (!status.HasPublishableKey)
                status.PendingSteps.Add("Configura StripeSettings:PublishableKey (pk_…).");
            if (!status.HasWebhookSecret)
                status.PendingSteps.Add($"Crea el webhook en Stripe apuntando a {status.WebhookPath} y configura StripeSettings:WebhookSecret (whsec_…).");
            if (status.PlansSynced < status.PlansTotal)
                status.PendingSteps.Add("Sincroniza los planes de pago con Stripe (crea productos y precios).");
            if (string.IsNullOrWhiteSpace(Settings.SuccessUrl) || string.IsNullOrWhiteSpace(Settings.CancelUrl))
                status.PendingSteps.Add("Configura StripeSettings:SuccessUrl y StripeSettings:CancelUrl (a dónde vuelve el usuario después de pagar).");
            return status;
        }

        public async Task<Session> CreateCheckoutSessionAsync(User user, SubscriptionType plan, bool annual, string? existingCustomerId, CancellationToken ct = default)
        {
            var priceId = annual ? plan.StripeAnnualPriceId : plan.StripeMonthlyPriceId;
            if (string.IsNullOrEmpty(priceId))
                throw new InvalidOperationException($"El plan {plan.Name} no tiene precio {(annual ? "anual" : "mensual")} en Stripe. Sincroniza los planes.");

            var metadata = new Dictionary<string, string>
            {
                ["userId"] = user.UserId.ToString(),
                ["planId"] = plan.SubscriptionTypeId.ToString(),
                ["annual"] = annual ? "true" : "false"
            };

            var sessionOptions = new SessionCreateOptions
            {
                Mode = "subscription",
                LineItems = [new SessionLineItemOptions { Price = priceId, Quantity = 1 }],
                ClientReferenceId = user.UserId.ToString(),
                SuccessUrl = AppendSessionId(Settings.SuccessUrl),
                CancelUrl = Settings.CancelUrl,
                AllowPromotionCodes = true,
                Metadata = metadata,
                SubscriptionData = new SessionSubscriptionDataOptions { Metadata = metadata }
            };
            if (!string.IsNullOrEmpty(existingCustomerId))
                sessionOptions.Customer = existingCustomerId;
            else
                sessionOptions.CustomerEmail = user.Email;

            return await new SessionService(Client()).CreateAsync(sessionOptions, cancellationToken: ct);
        }

        private static string AppendSessionId(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return url;
            return url + (url.Contains('?') ? "&" : "?") + "session_id={CHECKOUT_SESSION_ID}";
        }

        public Task<Stripe.BillingPortal.Session> CreatePortalSessionAsync(string customerId, CancellationToken ct = default)
            => new Stripe.BillingPortal.SessionService(Client()).CreateAsync(new Stripe.BillingPortal.SessionCreateOptions
            {
                Customer = customerId,
                ReturnUrl = string.IsNullOrWhiteSpace(Settings.PortalReturnUrl) ? Settings.SuccessUrl : Settings.PortalReturnUrl
            }, cancellationToken: ct);

        /// <summary>Crea en Stripe el producto y los precios (mensual y anual) de cada plan de pago que no los tenga.</summary>
        public async Task<StripeSyncResultDto> SyncPlansAsync(CancellationToken ct = default)
        {
            var client = Client();
            var products = new ProductService(client);
            var prices = new PriceService(client);
            var result = new StripeSyncResultDto();
            var currency = Settings.Currency.ToLowerInvariant();

            var plans = await context.SubscriptionTypes.Where(p => p.IsActive).ToListAsync(ct);
            foreach (var plan in plans)
            {
                if (plan.PriceInCents <= 0)
                {
                    result.PlansSkipped++;
                    continue;
                }

                if (string.IsNullOrEmpty(plan.StripeProductId))
                {
                    var product = await products.CreateAsync(new ProductCreateOptions
                    {
                        Name = $"Boccia Coaching · {plan.Name}",
                        Description = string.IsNullOrWhiteSpace(plan.Description) ? null : plan.Description,
                        Metadata = new Dictionary<string, string> { ["planId"] = plan.SubscriptionTypeId.ToString() }
                    }, cancellationToken: ct);
                    plan.StripeProductId = product.Id;
                    result.ProductsCreated++;
                    result.Messages.Add($"Producto creado para {plan.Name}.");
                }

                if (string.IsNullOrEmpty(plan.StripeMonthlyPriceId))
                {
                    var price = await prices.CreateAsync(new PriceCreateOptions
                    {
                        Product = plan.StripeProductId,
                        UnitAmount = plan.PriceInCents,
                        Currency = currency,
                        Recurring = new PriceRecurringOptions { Interval = "month" },
                        Metadata = new Dictionary<string, string> { ["planId"] = plan.SubscriptionTypeId.ToString() }
                    }, cancellationToken: ct);
                    plan.StripeMonthlyPriceId = price.Id;
                    result.PricesCreated++;
                    result.Messages.Add($"Precio mensual creado para {plan.Name}.");
                }

                if (plan.AnnualPriceInCents is > 0 && string.IsNullOrEmpty(plan.StripeAnnualPriceId))
                {
                    var price = await prices.CreateAsync(new PriceCreateOptions
                    {
                        Product = plan.StripeProductId,
                        UnitAmount = plan.AnnualPriceInCents,
                        Currency = currency,
                        Recurring = new PriceRecurringOptions { Interval = "year" },
                        Metadata = new Dictionary<string, string> { ["planId"] = plan.SubscriptionTypeId.ToString() }
                    }, cancellationToken: ct);
                    plan.StripeAnnualPriceId = price.Id;
                    result.PricesCreated++;
                    result.Messages.Add($"Precio anual creado para {plan.Name}.");
                }

                plan.UpdatedAt = DateTime.UtcNow;
            }

            await context.SaveChangesAsync(ct);
            if (result.ProductsCreated == 0 && result.PricesCreated == 0)
                result.Messages.Add("Todos los planes de pago ya estaban sincronizados.");
            return result;
        }

        public StripeEvent ConstructEvent(string json, string signatureHeader)
        {
            if (string.IsNullOrWhiteSpace(Settings.WebhookSecret) || !Settings.WebhookSecret.StartsWith("whsec_", StringComparison.Ordinal))
                throw new InvalidOperationException("Falta StripeSettings:WebhookSecret.");
            // throwOnApiVersionMismatch: false → acepta eventos de cuentas con otra versión de API.
            return EventUtility.ConstructEvent(json, signatureHeader, Settings.WebhookSecret, throwOnApiVersionMismatch: false);
        }
    }
}
