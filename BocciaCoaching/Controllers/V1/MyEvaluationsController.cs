using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Statistic;
using BocciaCoaching.Services.Statistics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>ES: Resultados de las evaluaciones del usuario autenticado (atleta).</summary>
    [Route("api/v1/me/evaluations")]
    [Tags("Perfil")]
    [Authorize]
    public sealed class MyEvaluationsController(IMyEvaluationsService service) : ApiControllerBase
    {
        /// <summary>Evaluaciones terminadas de fuerza, dirección y SAREMAS+ con sus resultados.</summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<MyEvaluationsDto>>> Get(CancellationToken ct)
            => FromResult(await service.GetAsync(User.GetUserId(), ct));
    }
}
