using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.TeamCoaches;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>ES: Entrenadores de un equipo (responsable y entrenadores invitados).</summary>
    [Route("api/v1/teams/{teamId:guid}/coaches")]
    [Tags("Equipos")]
    [Authorize]
    public sealed class TeamCoachesController(ITeamCoachesService service) : ApiControllerBase
    {
        /// <summary>Responsable y entrenadores del equipo (solo para sus entrenadores).</summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<TeamCoachesDto>>> List(Guid teamId, CancellationToken ct)
            => FromResult(await service.ListAsync(User.GetUserId(), teamId, ct));

        /// <summary>El responsable quita a un entrenador, o un entrenador sale del equipo (su propio id).</summary>
        [HttpDelete("{coachId:guid}")]
        public async Task<ActionResult<ResponseContract<bool>>> Remove(Guid teamId, Guid coachId, CancellationToken ct)
            => FromResult(await service.RemoveAsync(User.GetUserId(), teamId, coachId, ct));
    }
}
