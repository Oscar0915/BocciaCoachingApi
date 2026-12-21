using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: Pago de planes por transferencia, Nequi, PayPal...: el usuario reporta el pago con su
    /// comprobante y el equipo lo valida en el back office.
    /// </summary>
    [Route("api/v1/me/plan-payments")]
    [Tags("Pagos manuales")]
    [Authorize]
    public sealed class MyPlanPaymentsController(IManualPaymentService service) : ApiControllerBase
    {
        /// <summary>Planes que se pueden pagar, medios de pago activos y estado de mis pagos.</summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<MyPlanPaymentsDto>>> Get(CancellationToken ct)
            => FromResult(await service.GetMineAsync(User.GetUserId(), ct));

        /// <summary>Reporta un pago (comprobante en base64, máximo 5 MB).</summary>
        [HttpPost]
        [RequestSizeLimit(8_000_000)]
        public async Task<ActionResult<ResponseContract<MyPlanPaymentsDto>>> Submit(SubmitManualPaymentDto dto, CancellationToken ct)
            => FromResult(await service.SubmitAsync(User.GetUserId(), dto, ct));

        /// <summary>Cancela un pago que sigue en revisión.</summary>
        [HttpDelete("{id:guid}")]
        public async Task<ActionResult<ResponseContract<MyPlanPaymentsDto>>> Cancel(Guid id, CancellationToken ct)
            => FromResult(await service.CancelAsync(User.GetUserId(), id, ct));
    }
}

namespace BocciaCoaching.Controllers.V1.Admin
{
    /// <summary>ES: Validación de pagos manuales en el back office.</summary>
    [Route("api/v1/admin/plan-payments")]
    [Tags("Back office · Pagos")]
    [Authorize(Roles = AuthRoles.Admin)]
    public sealed class AdminPlanPaymentsController(IManualPaymentService service) : ApiControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<ResponseContract<PagedResult<AdminManualPaymentListItemDto>>>> Search(
            [FromQuery] AdminManualPaymentQuery query, CancellationToken ct)
            => FromResult(await service.AdminSearchAsync(query, ct));

        [HttpGet("pending-count")]
        public async Task<ActionResult<ResponseContract<int>>> PendingCount(CancellationToken ct)
            => FromResult(await service.AdminPendingCountAsync(ct));

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<ResponseContract<AdminManualPaymentDetailDto>>> Get(Guid id, CancellationToken ct)
            => FromResult(await service.AdminGetAsync(id, ct));

        /// <summary>Comprobante (base64).</summary>
        [HttpGet("{id:guid}/receipt")]
        public async Task<ActionResult<ResponseContract<ReceiptContentDto>>> Receipt(Guid id, CancellationToken ct)
            => FromResult(await service.AdminReceiptAsync(id, ct));

        /// <summary>Aprueba: registra el pago y activa o extiende el plan.</summary>
        [HttpPost("{id:guid}/approve")]
        public async Task<ActionResult<ResponseContract<AdminManualPaymentDetailDto>>> Approve(Guid id, ApproveManualPaymentDto dto, CancellationToken ct)
            => FromResult(await service.AdminApproveAsync(id, User.GetUserId(), dto, ct));

        [HttpPost("{id:guid}/reject")]
        public async Task<ActionResult<ResponseContract<AdminManualPaymentDetailDto>>> Reject(Guid id, RejectManualPaymentDto dto, CancellationToken ct)
            => FromResult(await service.AdminRejectAsync(id, User.GetUserId(), dto, ct));
    }

    /// <summary>ES: Medios de pago que ve el usuario al pagar un plan.</summary>
    [Route("api/v1/admin/payment-methods")]
    [Tags("Back office · Pagos")]
    [Authorize(Roles = AuthRoles.Admin)]
    public sealed class AdminPaymentMethodsController(IManualPaymentService service) : ApiControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<ResponseContract<List<PaymentMethodDto>>>> List(CancellationToken ct)
            => FromResult(await service.AdminMethodsAsync(ct));

        [HttpPut("{key}")]
        public async Task<ActionResult<ResponseContract<PaymentMethodDto>>> Update(string key, UpdatePaymentMethodDto dto, CancellationToken ct)
            => FromResult(await service.AdminUpdateMethodAsync(key, dto, ct));
    }
}
