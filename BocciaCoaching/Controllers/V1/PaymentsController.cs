using BocciaCoaching.Data;
using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Controllers.V1
{
    public sealed class CheckoutRequestDto
    {
        public Guid PlanId { get; set; }
        public bool Annual { get; set; }
    }

    public sealed class CheckoutResponseDto
    {
        public string Url { get; set; } = string.Empty;
        public string SessionId { get; set; } = string.Empty;
    }

    public sealed class PaymentsConfigDto
    {
        public bool Enabled { get; set; }
        public string? PublishableKey { get; set; }
        public string Currency { get; set; } = "USD";
    }

    /// <summary>
    /// ES: Pagos con Stripe para la app: Checkout (contratar un plan), portal de facturación
    /// (cambiar tarjeta, cambiar de plan, cancelar) y webhook de Stripe. Ver docs/STRIPE.md.
    /// </summary>
    [Route("api/v1/payments")]
    [Tags("Pagos (Stripe)")]
    public sealed class PaymentsController(
        IStripeGateway stripe,
        IStripeWebhookProcessor webhooks,
        ApplicationDbContext context,
        ILogger<PaymentsController> logger) : ApiControllerBase
    {
        /// <summary>Si los pagos están habilitados y la clave pública para la app.</summary>
        [HttpGet("config")]
        [AllowAnonymous]
        public ActionResult<ResponseContract<PaymentsConfigDto>> Config()
            => FromResult(ResponseContract<PaymentsConfigDto>.Ok(new PaymentsConfigDto
            {
                Enabled = stripe.IsConfigured,
                PublishableKey = stripe.IsConfigured ? stripe.Settings.PublishableKey : null,
                Currency = stripe.Settings.Currency
            }));

        /// <summary>
        /// Crea una sesión de Stripe Checkout para contratar un plan. La app abre <c>url</c> en el
        /// navegador; al pagar, Stripe avisa por webhook y la suscripción queda activa.
        /// </summary>
        [HttpPost("checkout")]
        [Authorize]
        public async Task<ActionResult<ResponseContract<CheckoutResponseDto>>> Checkout(CheckoutRequestDto request, CancellationToken ct)
        {
            if (!stripe.IsConfigured)
                return FromResult(ResponseContract<CheckoutResponseDto>.Error("Los pagos en línea aún no están habilitados."));

            var userId = User.GetUserId();
            var user = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == userId, ct);
            var plan = await context.SubscriptionTypes.AsNoTracking()
                .FirstOrDefaultAsync(p => p.SubscriptionTypeId == request.PlanId && p.IsActive, ct);
            if (user is null || plan is null)
                return FromResult(ResponseContract<CheckoutResponseDto>.NotFound("El plan no existe o no está disponible."));
            if (plan.PriceInCents <= 0)
                return FromResult(ResponseContract<CheckoutResponseDto>.Invalid("Este plan es gratuito; no requiere pago."));

            var customerId = await context.Subscriptions.AsNoTracking()
                .Where(s => s.UserId == userId && s.StripeCustomerId != null)
                .OrderByDescending(s => s.StartDate)
                .Select(s => s.StripeCustomerId)
                .FirstOrDefaultAsync(ct);

            try
            {
                var session = await stripe.CreateCheckoutSessionAsync(user, plan, request.Annual, customerId, ct);
                return FromResult(ResponseContract<CheckoutResponseDto>.Ok(new CheckoutResponseDto { Url = session.Url, SessionId = session.Id }));
            }
            catch (InvalidOperationException ex)
            {
                return FromResult(ResponseContract<CheckoutResponseDto>.Invalid(ex.Message));
            }
            catch (Stripe.StripeException ex)
            {
                logger.LogError(ex, "Stripe rechazó la creación del checkout.");
                return FromResult(ResponseContract<CheckoutResponseDto>.Error("No se pudo iniciar el pago. Intenta más tarde."));
            }
        }

        /// <summary>Portal de facturación de Stripe del usuario (tarjeta, facturas, cambio de plan, cancelación).</summary>
        [HttpPost("portal")]
        [Authorize]
        public async Task<ActionResult<ResponseContract<CheckoutResponseDto>>> Portal(CancellationToken ct)
        {
            if (!stripe.IsConfigured)
                return FromResult(ResponseContract<CheckoutResponseDto>.Error("Los pagos en línea aún no están habilitados."));

            var userId = User.GetUserId();
            var customerId = await context.Subscriptions.AsNoTracking()
                .Where(s => s.UserId == userId && s.StripeCustomerId != null)
                .OrderByDescending(s => s.StartDate)
                .Select(s => s.StripeCustomerId)
                .FirstOrDefaultAsync(ct);
            if (customerId is null)
                return FromResult(ResponseContract<CheckoutResponseDto>.NotFound("No tienes pagos registrados en Stripe."));

            try
            {
                var session = await stripe.CreatePortalSessionAsync(customerId, ct);
                return FromResult(ResponseContract<CheckoutResponseDto>.Ok(new CheckoutResponseDto { Url = session.Url, SessionId = session.Id }));
            }
            catch (Stripe.StripeException ex)
            {
                logger.LogError(ex, "Stripe rechazó la sesión del portal.");
                return FromResult(ResponseContract<CheckoutResponseDto>.Error("No se pudo abrir el portal de pagos."));
            }
        }

        /// <summary>
        /// Webhook de Stripe. Configúralo en el Dashboard de Stripe con los eventos
        /// checkout.session.completed, invoice.paid, invoice.payment_failed,
        /// customer.subscription.updated, customer.subscription.deleted y charge.refunded.
        /// </summary>
        [HttpPost("stripe/webhook")]
        [AllowAnonymous]
        [ApiExplorerSettings(IgnoreApi = true)]
        public async Task<IActionResult> Webhook(CancellationToken ct)
        {
            string json;
            using (var reader = new StreamReader(Request.Body))
                json = await reader.ReadToEndAsync(ct);

            Stripe.Event stripeEvent;
            try
            {
                stripeEvent = stripe.ConstructEvent(json, Request.Headers["Stripe-Signature"].ToString());
            }
            catch (Exception ex) when (ex is Stripe.StripeException or InvalidOperationException)
            {
                logger.LogWarning("Webhook de Stripe rechazado: {Message}", ex.Message);
                return BadRequest();
            }

            try
            {
                var processed = await webhooks.ProcessAsync(stripeEvent, ct);
                return processed ? Ok() : StatusCode(StatusCodes.Status409Conflict);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error procesando el evento {Type} {Id} de Stripe.", stripeEvent.Type, stripeEvent.Id);
                return StatusCode(StatusCodes.Status500InternalServerError);
            }
        }
    }
}
