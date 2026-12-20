using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.TeamMembers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>ES: Deportistas de un equipo: salir del equipo o quitarlo.</summary>
    [Route("api/v1/teams/{teamId:guid}/athletes")]
    [Tags("Equipos")]
    [Authorize]
    public sealed class TeamAthletesController(ITeamAthletesService service) : ApiControllerBase
    {
        /// <summary>Un entrenador del equipo quita al deportista, o el deportista sale (su propio id). Sus evaluaciones se conservan.</summary>
        [HttpDelete("{athleteId:guid}")]
        public async Task<ActionResult<ResponseContract<bool>>> Remove(Guid teamId, Guid athleteId, CancellationToken ct)
            => FromResult(await service.RemoveAsync(User.GetUserId(), teamId, athleteId, ct));
    }
}
