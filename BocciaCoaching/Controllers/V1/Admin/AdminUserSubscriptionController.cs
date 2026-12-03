using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.Admin;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1.Admin
{
    /// <summary>
    /// ES: Back office — plan de suscripción de un usuario (asignación manual, sin Stripe). Solo Admin.
    /// </summary>
    [Route("api/v1/admin/users/{userId:guid}/subscription")]
    [Tags("Back office · Usuarios")]
    [Authorize(Roles = AuthRoles.Admin)]
    public sealed class AdminUserSubscriptionController(IAdminUserSubscriptionService service) : ApiControllerBase
    {
        private Guid ActorId => User.GetUserId();

        /// <summary>Plan actual, plan que realmente se aplica (o el por defecto) e historial.</summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<AdminUserSubscriptionDto>>> Get(Guid userId, CancellationToken ct)
            => FromResult(await service.GetAsync(userId, ct));

        /// <summary>
        /// Asigna un plan (reemplaza el actual). Sin fecha de fin no vence. Si el usuario paga con Stripe hay que
        /// enviar <c>replacePaid: true</c> (el cobro en Stripe no se cancela). Se notifica al usuario por correo.
        /// </summary>
        [HttpPut]
        public async Task<ActionResult<ResponseContract<AdminUserSubscriptionDto>>> Assign(Guid userId, AdminAssignPlanDto request, CancellationToken ct)
            => FromResult(await service.AssignAsync(ActorId, userId, request, ct));

        /// <summary>Retira el plan asignado: el usuario vuelve al plan por defecto.</summary>
        [HttpDelete]
        public async Task<ActionResult<ResponseContract<AdminUserSubscriptionDto>>> Remove(Guid userId, CancellationToken ct)
            => FromResult(await service.RemoveAsync(ActorId, userId, ct));
    }
}
