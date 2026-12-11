using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Planning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: Autorizaciones de doble carga: el entrenador de un equipo regional, de liga o de club pide a
    /// la Selección permiso para programar al atleta un día en el que entrena (o compite) con ella.
    /// </summary>
    [Route("api/v1/double-load")]
    [Tags("Planificación")]
    [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin)]
    public sealed class DoubleLoadController(IDoubleLoadService service) : ApiControllerBase
    {
        private bool IsAdmin => User.IsInRole(AuthRoles.Admin);

        /// <summary>Solicitudes recibidas (mis equipos de Selección) y enviadas por mí.</summary>
        [HttpGet("requests")]
        public async Task<ActionResult<ResponseContract<DoubleLoadInboxDto>>> Inbox(CancellationToken ct)
            => FromResult(await service.InboxAsync(User.GetUserId(), ct));

        /// <summary>Pide autorización para un día de la semana (lunes … domingo).</summary>
        [HttpPost("requests")]
        public async Task<ActionResult<ResponseContract<DoubleLoadRequestDto>>> Create(
            CreateDoubleLoadRequestDto dto, CancellationToken ct)
            => FromResult(await service.CreateAsync(User.GetUserId(), IsAdmin, dto, ct));

        /// <summary>La Selección autoriza o rechaza (el rechazo lleva motivo).</summary>
        [HttpPut("requests/{requestId:guid}/decision")]
        public async Task<ActionResult<ResponseContract<DoubleLoadRequestDto>>> Decide(
            Guid requestId, DecideDoubleLoadDto dto, CancellationToken ct)
            => FromResult(await service.DecideAsync(User.GetUserId(), IsAdmin, requestId, dto, ct));

        /// <summary>Quien pidió cancela una solicitud pendiente.</summary>
        [HttpDelete("requests/{requestId:guid}")]
        public async Task<ActionResult<ResponseContract<bool>>> Cancel(Guid requestId, CancellationToken ct)
            => FromResult(await service.CancelAsync(User.GetUserId(), requestId, ct));
    }
}
