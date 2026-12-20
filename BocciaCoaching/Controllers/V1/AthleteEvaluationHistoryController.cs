using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Sharing;
using BocciaCoaching.Services.Statistics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>ES: Historial de evaluaciones del atleta en todos sus equipos (solo lectura).</summary>
    [Route("api/v1/athletes/{athleteId:guid}/evaluation-history")]
    [Tags("Evaluaciones")]
    [Authorize]
    public sealed class AthleteEvaluationHistoryController(IAthleteEvaluationHistoryService service) : ApiControllerBase
    {
        /// <summary>Todas las evaluaciones del atleta (también de equipos anteriores). Para el atleta y sus entrenadores actuales.</summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<AthleteEvaluationHistoryDto>>> List(Guid athleteId, CancellationToken ct)
            => FromResult(await service.ListAsync(User.GetUserId(), athleteId, ct));

        /// <summary>Lanzamientos del atleta en una evaluación (strength | direction | saremas).</summary>
        [HttpGet("{kind}/{id:guid}")]
        public async Task<ActionResult<ResponseContract<ShareEvaluationDetailDto>>> Detail(Guid athleteId, string kind, Guid id, CancellationToken ct)
            => FromResult(await service.DetailAsync(User.GetUserId(), athleteId, kind, id, ct));
    }
}
