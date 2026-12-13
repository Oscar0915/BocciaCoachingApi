using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Training;
using BocciaCoaching.Services.Wellness;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: Copiar una sesión a otra fecha (para el mismo atleta u otros del equipo) y moverla de día
    /// mientras no se haya iniciado. Solo quien puede modificar la sesión y las semanas de destino.
    /// </summary>
    [Route("api/v1/coach/training/sessions/{sessionId:guid}")]
    [Tags("Copiar y mover sesiones")]
    [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin)]
    public sealed class SessionScheduleController(
        ISessionScheduleService schedule,
        ISessionAccess access,
        IOptions<WellnessOptions> options) : ApiControllerBase
    {
        /// <summary>ES: Hoy en la zona horaria del usuario (cabecera X-Time-Zone).</summary>
        private DateTime Today =>
            TimeZoneInfo.ConvertTime(DateTime.UtcNow, WellnessRequester.From(User, Request, options.Value).TimeZone).Date;

        private Func<Guid, Task<bool>> CanManage(CancellationToken ct) =>
            microcycleId => access.CanManageMicrocycleAsync(User, microcycleId, ct);

        private ActionResult<ResponseContract<T>> Denied<T>() =>
            StatusCode(StatusCodes.Status403Forbidden, ResponseContract<T>.Forbidden("Solo el entrenador del atleta puede modificar esta sesión."));

        /// <summary>ES: Fecha, atleta, si se puede mover y a qué atletas del equipo se puede copiar.</summary>
        [HttpGet("schedule-options")]
        public async Task<ActionResult<ResponseContract<SessionScheduleOptionsDto>>> Options(Guid sessionId, CancellationToken ct)
        {
            if (!await access.CanManageSessionAsync(User, sessionId, ct)) return Denied<SessionScheduleOptionsDto>();
            return FromResult(await schedule.OptionsAsync(sessionId, Today, CanManage(ct), ct));
        }

        /// <summary>ES: Copia la planificación de la sesión a una fecha (y a los atletas indicados).</summary>
        [HttpPost("copy")]
        public async Task<ActionResult<ResponseContract<SessionCopyResultDto>>> Copy(Guid sessionId, CopySessionDto dto, CancellationToken ct)
        {
            if (!await access.CanManageSessionAsync(User, sessionId, ct)) return Denied<SessionCopyResultDto>();
            return FromResult(await schedule.CopyAsync(sessionId, dto, User.GetUserId(), Today, CanManage(ct), ct));
        }

        /// <summary>ES: Mueve la sesión a otra fecha (y hora) si aún no se ha iniciado.</summary>
        [HttpPost("move")]
        public async Task<ActionResult<ResponseContract<SessionPlacementDto>>> Move(Guid sessionId, MoveSessionDto dto, CancellationToken ct)
        {
            if (!await access.CanManageSessionAsync(User, sessionId, ct)) return Denied<SessionPlacementDto>();
            return FromResult(await schedule.MoveAsync(sessionId, dto, User.GetUserId(), Today, CanManage(ct), ct));
        }
    }
}
