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
    /// ES: Resultados por mano (derecha / izquierda) de las evaluaciones. En la evaluación
    /// simultánea con ambas manos el atleta lanza dos veces en cada zona, una con cada mano.
    /// </summary>
    [Route("api/v1/evaluations")]
    [Tags("Evaluaciones")]
    [Authorize]
    public sealed class EvaluationHandsController(IHandStatsService service) : ApiControllerBase
    {
        /// <summary>Resultados por mano. <c>type</c>: fuerza | direccion | saremas.</summary>
        [HttpGet("{type}/{evaluationId:guid}/hands")]
        public async Task<ActionResult<ResponseContract<EvaluationHandsDto>>> Get(string type, Guid evaluationId, CancellationToken ct)
            => FromResult(await service.GetAsync(type, evaluationId, User.GetUserId(), User.IsInRole(AuthRoles.Admin), ct));
    }
}
