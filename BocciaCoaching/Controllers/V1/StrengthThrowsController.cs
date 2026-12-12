using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Statistic;
using BocciaCoaching.Services.Statistics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: Lanzamientos de las evaluaciones de control de fuerza de un equipo, para el análisis
    /// de estadísticas. El entrenador ve a todo el equipo; un atleta solo sus lanzamientos.
    /// </summary>
    [Route("api/v1/teams")]
    [Tags("Estadísticas")]
    [Authorize]
    public sealed class StrengthThrowsController(IStrengthThrowsService service, IAccessGuard access) : ApiControllerBase
    {
        [HttpGet("{teamId:guid}/strength-throws")]
        public async Task<ActionResult<ResponseContract<TeamStrengthThrowsDto>>> Get(Guid teamId, CancellationToken ct)
        {
            if (!await access.CanViewTeamAsync(User, teamId, ct)) return this.Denied<TeamStrengthThrowsDto>();
            var seesTeam = User.IsInRole(AuthRoles.Admin) || User.IsInRole(AuthRoles.Coach);
            return FromResult(await service.GetAsync(teamId, seesTeam ? null : User.GetUserId(), ct));
        }
    }
}
