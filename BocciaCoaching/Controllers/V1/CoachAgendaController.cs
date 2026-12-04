using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.Agenda;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Agenda;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: Agenda del entrenador: sus actividades y las sesiones que programó a sus atletas.
    /// </summary>
    [Route("api/v1/coach")]
    [Tags("Agenda del entrenador")]
    [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin)]
    public sealed class CoachAgendaController(ICoachAgendaService service) : ApiControllerBase
    {
        /// <summary>Actividades y sesiones entre <c>from</c> y <c>to</c> (yyyy-MM-dd, máximo 120 días).</summary>
        [HttpGet("agenda")]
        public async Task<ActionResult<ResponseContract<CoachAgendaDto>>> Agenda(
            [FromQuery] DateTime from, [FromQuery] DateTime to, [FromQuery] Guid? teamId, CancellationToken ct)
            => FromResult(await service.AgendaAsync(User.GetUserId(), from, to, teamId, ct));

        [HttpPost("activities")]
        public async Task<ActionResult<ResponseContract<CoachActivityDto>>> Create(CoachActivityDto dto, CancellationToken ct)
            => FromResult(await service.SaveActivityAsync(User.GetUserId(), null, dto, ct));

        [HttpPut("activities/{id:guid}")]
        public async Task<ActionResult<ResponseContract<CoachActivityDto>>> Update(Guid id, CoachActivityDto dto, CancellationToken ct)
            => FromResult(await service.SaveActivityAsync(User.GetUserId(), id, dto, ct));

        [HttpDelete("activities/{id:guid}")]
        public async Task<ActionResult<ResponseContract<bool>>> Delete(Guid id, CancellationToken ct)
            => FromResult(await service.DeleteActivityAsync(User.GetUserId(), id, ct));
    }
}
