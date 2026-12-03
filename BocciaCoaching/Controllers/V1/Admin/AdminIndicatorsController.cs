using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.Admin;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.BackOffice;
using BocciaCoaching.Services.Maintenance;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1.Admin
{
    /// <summary>ES: Back office — indicadores de uso de la aplicación. Roles Admin y Support.</summary>
    [Route("api/v1/admin/indicators")]
    [Tags("Back office · Indicadores de la app")]
    [Authorize(Roles = AuthRoles.BackOffice)]
    public sealed class AdminIndicatorsController(IAppIndicatorsService service, IStatisticsMaintenanceService maintenance) : ApiControllerBase
    {
        /// <summary>
        /// Recalcula las estadísticas de fuerza y dirección a partir de los lanzamientos (escala 0-100),
        /// crea las que falten y las tablas auxiliares. Se ejecuta también al iniciar la API. Solo Admin.
        /// </summary>
        [HttpPost("statistics/recalculate")]
        [Authorize(Roles = AuthRoles.Admin)]
        public async Task<ActionResult<ResponseContract<StatisticsMaintenanceResult>>> RecalculateStatistics(CancellationToken ct)
            => FromResult(ResponseContract<StatisticsMaintenanceResult>.Ok(await maintenance.RunAsync(ct), "Estadísticas recalculadas."));

        /// <summary>
        /// Resumen: evaluaciones de fuerza, dirección y SAREMAS+ por estado (pendientes, terminadas,
        /// canceladas), equipos, macrociclos, sesiones de entrenamiento, bienestar y evolución mensual.
        /// Filtro opcional por rango de fechas de evaluación (<c>?from=2026-01-01&amp;to=2026-12-31</c>).
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<AppIndicatorsDto>>> Summary([FromQuery] IndicatorsRangeQuery query, CancellationToken ct)
            => FromResult(await service.GetSummaryAsync(query, ct));

        /// <summary>
        /// Listado paginado de evaluaciones de los tres tipos, con filtros por tipo
        /// (strength, direction, saremas), estado (pending, completed, cancelled), equipo, texto,
        /// rango de fechas y pendientes sin actividad (<c>stale=true</c>).
        /// </summary>
        [HttpGet("evaluations")]
        public async Task<ActionResult<ResponseContract<PagedResult<AdminEvaluationItemDto>>>> Evaluations([FromQuery] AdminEvaluationQuery query, CancellationToken ct)
            => FromResult(await service.SearchEvaluationsAsync(query, ct));

        /// <summary>
        /// Elimina una evaluación registrada por error (fuerza, dirección o SAREMAS+) con sus
        /// lanzamientos, atletas inscritos y estadísticas. Solo Admin. El motivo es obligatorio
        /// y queda en el log (<c>?reason=...</c>).
        /// </summary>
        [HttpDelete("evaluations/{kind}/{evaluationId:guid}")]
        [Authorize(Roles = AuthRoles.Admin)]
        public async Task<ActionResult<ResponseContract<AdminEvaluationDeletedDto>>> DeleteEvaluation(
            string kind, Guid evaluationId, [FromQuery] string? reason, CancellationToken ct)
            => FromResult(await service.DeleteEvaluationAsync(User.GetUserId(), kind, evaluationId, reason, ct));

        /// <summary>Listado paginado de equipos con sus atletas y evaluaciones terminadas y pendientes por tipo.</summary>
        [HttpGet("teams")]
        public async Task<ActionResult<ResponseContract<PagedResult<AdminTeamActivityDto>>>> Teams([FromQuery] AdminTeamActivityQuery query, CancellationToken ct)
            => FromResult(await service.SearchTeamsAsync(query, ct));
    }
}
