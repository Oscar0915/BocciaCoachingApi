using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Team;
using BocciaCoaching.Services.TeamHome;
using BocciaCoaching.Services.Wellness;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>ES: Inicio del entrenador: resumen real del equipo en una sola consulta.</summary>
    [Route("api/v1/teams/{teamId:guid}/home")]
    [Tags("Teams")]
    [Authorize]
    public sealed class TeamHomeController(ITeamHomeService service, IOptions<WellnessOptions> options) : ApiControllerBase
    {
        /// <summary>
        /// Atletas, bienestar de hoy, evaluaciones abiertas y recientes, rendimiento por atleta,
        /// macrociclos en curso, próximos eventos y sesiones de la semana.
        /// "Hoy" se calcula con la cabecera <c>X-Time-Zone</c>.
        /// </summary>
        [HttpGet]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ResponseContract<TeamHomeDto>>> Get(Guid teamId, CancellationToken ct)
            => FromResult(await service.GetAsync(WellnessRequester.From(User, Request, options.Value), teamId, ct));
    }
}
