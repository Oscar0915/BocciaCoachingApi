using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.Admin;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Finance;
using BocciaCoaching.Services.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1.Admin
{
    /// <summary>ES: Back office — finanzas (ingresos, MRR, suscripciones y pagos de Stripe). Solo Admin.</summary>
    [Route("api/v1/admin/finance")]
    [Tags("Back office · Finanzas")]
    [Authorize(Roles = AuthRoles.Admin)]
    public sealed class AdminFinanceController(IFinanceService finance, IStripeGateway stripe, ILogger<AdminFinanceController> logger) : ApiControllerBase
    {
        /// <summary>
        /// Indicadores del periodo (por defecto el mes en curso): ingresos brutos, reembolsos y netos,
        /// comparación con el periodo anterior, MRR/ARR, suscripciones por estado y plan, cancelaciones,
        /// pagos fallidos y evolución de los últimos 12 meses. Montos en centavos.
        /// </summary>
        [HttpGet("summary")]
        public async Task<ActionResult<ResponseContract<FinanceSummaryDto>>> Summary([FromQuery] FinanceRangeQuery query, CancellationToken ct)
            => FromResult(await finance.GetSummaryAsync(query, ct));

        /// <summary>Pagos paginados (filtros: estado, plan, texto, fechas).</summary>
        [HttpGet("payments")]
        public async Task<ActionResult<ResponseContract<PagedResult<FinancePaymentItemDto>>>> Payments([FromQuery] FinancePaymentQuery query, CancellationToken ct)
            => FromResult(await finance.SearchPaymentsAsync(query, ct));

        /// <summary>Suscripciones paginadas (filtros: estado, plan, origen stripe/manual, texto).</summary>
        [HttpGet("subscriptions")]
        public async Task<ActionResult<ResponseContract<PagedResult<FinanceSubscriptionItemDto>>>> Subscriptions([FromQuery] FinanceSubscriptionQuery query, CancellationToken ct)
            => FromResult(await finance.SearchSubscriptionsAsync(query, ct));

        /// <summary>Estado de la integración con Stripe y pasos pendientes (no expone claves).</summary>
        [HttpGet("stripe/status")]
        public async Task<ActionResult<ResponseContract<StripeStatusDto>>> StripeStatus(CancellationToken ct)
            => FromResult(ResponseContract<StripeStatusDto>.Ok(await stripe.GetStatusAsync(ct)));

        /// <summary>Crea en Stripe los productos y precios de los planes de pago que no los tengan.</summary>
        [HttpPost("stripe/sync-plans")]
        public async Task<ActionResult<ResponseContract<StripeSyncResultDto>>> SyncPlans(CancellationToken ct)
        {
            if (!stripe.IsConfigured)
                return FromResult(ResponseContract<StripeSyncResultDto>.Invalid("Stripe no está configurado (falta la clave secreta)."));
            try
            {
                var result = await stripe.SyncPlansAsync(ct);
                return FromResult(ResponseContract<StripeSyncResultDto>.Ok(result, "Planes sincronizados con Stripe."));
            }
            catch (Stripe.StripeException ex)
            {
                logger.LogError(ex, "Error sincronizando planes con Stripe.");
                return FromResult(ResponseContract<StripeSyncResultDto>.Error($"Stripe respondió: {ex.StripeError?.Message ?? ex.Message}"));
            }
        }
    }
}
