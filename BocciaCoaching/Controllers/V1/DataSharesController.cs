using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Sharing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: Compartir información de un atleta entre entrenadores. Lo inicia el entrenador que comparte, el que
    /// quiere ver o el atleta; siempre lo aprueba el atleta. Quien recibe solo ve lo de los permisos vigentes.
    /// </summary>
    [Route("api/v1/data-shares")]
    [Tags("Compartir información")]
    [Authorize]
    public sealed class DataSharesController(IDataShareService service) : ApiControllerBase
    {
        private Guid Me => User.GetUserId();

        /// <summary>Entrenadores del atleta (de sus equipos) o, con <paramref name="search"/> (3+ letras), cualquiera de la app.</summary>
        [HttpGet("coaches")]
        public async Task<ActionResult<ResponseContract<List<DataSharePersonDto>>>> Coaches([FromQuery] Guid athleteId, [FromQuery] string? search, CancellationToken ct)
            => FromResult(await service.CoachesForAsync(Me, athleteId, search, ct));

        /// <summary>Evaluaciones que se pueden elegir una por una (las del equipo de quien comparte o todas si es el atleta).</summary>
        [HttpGet("evaluations")]
        public async Task<ActionResult<ResponseContract<List<ShareEvaluationDto>>>> Evaluations([FromQuery] Guid athleteId, CancellationToken ct)
            => FromResult(await service.ShareableEvaluationsAsync(Me, athleteId, ct));

        /// <summary>Compartir (entrenador o atleta) o pedir (Request = true) información.</summary>
        [HttpPost]
        public async Task<ActionResult<ResponseContract<DataShareDto>>> Create(CreateDataShareDto dto, CancellationToken ct)
            => FromResult(await service.CreateAsync(Me, dto, ct));

        /// <summary>Solicitudes por aprobar, vigentes, enviadas e historial de quien consulta.</summary>
        [HttpGet("mine")]
        public async Task<ActionResult<ResponseContract<MyDataSharesDto>>> Mine(CancellationToken ct)
            => FromResult(await service.MineAsync(Me, ct));

        /// <summary>El atleta aprueba una solicitud.</summary>
        [HttpPost("{id:guid}/approve")]
        public async Task<ActionResult<ResponseContract<DataShareDto>>> Approve(Guid id, CancellationToken ct)
            => FromResult(await service.DecideAsync(Me, id, true, ct));

        /// <summary>El atleta rechaza una solicitud.</summary>
        [HttpPost("{id:guid}/reject")]
        public async Task<ActionResult<ResponseContract<DataShareDto>>> Reject(Guid id, CancellationToken ct)
            => FromResult(await service.DecideAsync(Me, id, false, ct));

        /// <summary>Quitar un acceso vigente o cancelar una solicitud (cualquiera que participe).</summary>
        [HttpPost("{id:guid}/revoke")]
        public async Task<ActionResult<ResponseContract<DataShareDto>>> Revoke(Guid id, CancellationToken ct)
            => FromResult(await service.RevokeAsync(Me, id, ct));

        /// <summary>Atletas que compartieron información con quien consulta.</summary>
        [HttpGet("shared-with-me")]
        public async Task<ActionResult<ResponseContract<List<SharedAthleteDto>>>> SharedWithMe(CancellationToken ct)
            => FromResult(await service.SharedWithMeAsync(Me, ct));

        /// <summary>La información compartida de un atleta (solo lectura).</summary>
        [HttpGet("shared-with-me/{athleteId:guid}")]
        public async Task<ActionResult<ResponseContract<SharedAthleteDto>>> SharedAthlete(Guid athleteId, CancellationToken ct)
            => FromResult(await service.SharedAthleteAsync(Me, athleteId, ct));

        /// <summary>Detalle de una evaluación compartida (solo los lanzamientos del atleta).</summary>
        [HttpGet("shared-with-me/{athleteId:guid}/evaluations/{kind}/{id:guid}")]
        public async Task<ActionResult<ResponseContract<ShareEvaluationDetailDto>>> SharedEvaluation(Guid athleteId, string kind, Guid id, CancellationToken ct)
            => FromResult(await service.SharedEvaluationAsync(Me, athleteId, kind, id, ct));
    }
}
