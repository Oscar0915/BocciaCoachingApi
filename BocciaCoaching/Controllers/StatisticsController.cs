using Microsoft.AspNetCore.Authorization;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Statistic;
using BocciaCoaching.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class StatisticsController : ControllerBase
    {
        private readonly IStatisticsService _statisticsService;
        private readonly IAccessGuard _access;
        private readonly BocciaCoaching.Services.Planning.IMacrocycleCollabService _collab;

        private CancellationToken Ct => HttpContext.RequestAborted;

        /// <summary>ES: Un entrenador solo consulta sus propios datos: coachId vacío u otro → el suyo (Admin: el pedido).</summary>
        private Guid? OwnCoach(Guid? coachId) => User.IsAdmin() ? coachId : User.GetUserId();

        public StatisticsController(IStatisticsService statisticsService, IAccessGuard access, BocciaCoaching.Services.Planning.IMacrocycleCollabService collab)
        {
            _statisticsService = statisticsService;
            _access = access;
            _collab = collab;
        }

        /// <summary>
        /// Obtiene las estadísticas recientes de evaluación de fuerza para un coach y equipo específico
        /// </summary>
        /// <param name="coachId">ID del coach</param>
        /// <param name="teamId">ID del equipo</param>
        /// <returns>Lista de estadísticas recientes</returns>
        [HttpGet("RecentStrengthStats")]
        public async Task<ActionResult<ResponseContract<List<StrengthTestSummaryDto>>>> GetRecentStatistics(
            [FromQuery] Guid coachId, 
            [FromQuery] Guid teamId)
        {
            if (!(_access.IsSelfOrAdmin(User, coachId) && await _access.CanManageTeamAsync(User, teamId, Ct))) return this.Denied<List<StrengthTestSummaryDto>>();
            if (coachId == Guid.Empty || teamId == Guid.Empty)
            {
                return BadRequest(ResponseContract<List<StrengthTestSummaryDto>>.Fail("Coach ID y Team ID son requeridos y deben ser válidos"));
            }

            var result = await _statisticsService.GetRecentStatistics(coachId, teamId);
            return Ok(result);
        }

        /// <summary>
        /// Obtiene todas las estadísticas de evaluación de fuerza filtradas por equipo, incluyendo promedios del equipo
        /// </summary>
        /// <param name="teamId">ID del equipo para filtrar las estadísticas</param>
        /// <returns>Estadísticas completas del equipo con información individual de cada atleta y promedios del equipo</returns>
        [HttpGet("TeamStrengthStats/{teamId}")]
        public async Task<ActionResult<ResponseContract<TeamStrengthStatisticsDto>>> GetTeamStrengthStatistics(Guid teamId)
        {
            if (!(await _access.CanViewTeamAsync(User, teamId, Ct))) return this.Denied<TeamStrengthStatisticsDto>();
            if (teamId == Guid.Empty)
            {
                return BadRequest(ResponseContract<TeamStrengthStatisticsDto>.Fail("Team ID debe ser un valor válido mayor a 0"));
            }

            var result = await _statisticsService.GetTeamStrengthStatistics(teamId);
            
            if (!result.Success)
            {
                return NotFound(result);
            }

            return Ok(result);
        }

        /// <summary>
        /// Depuración: Obtiene información detallada sobre las evaluaciones de un equipo para diagnosticar problemas
        /// </summary>
        /// <param name="teamId">ID del equipo para depurar</param>
        /// <returns>Información detallada de evaluaciones, atletas y estadísticas del equipo</returns>
        [Authorize(Roles = AuthRoles.Admin)]
        [HttpGet("DebugTeamEvaluations/{teamId}")]
        public async Task<ActionResult<ResponseContract<object>>> GetTeamEvaluationsDebug(Guid teamId)
        {
            if (teamId == Guid.Empty)
            {
                return BadRequest(ResponseContract<object>.Fail("Team ID debe ser un valor válido mayor a 0"));
            }

            var result = await _statisticsService.GetTeamEvaluationsDebug(teamId);
            return Ok(result);
        }

        /// <summary>
        /// Obtiene estadísticas individualizadas por evaluación para un equipo, incluyendo evaluaciones no finalizadas
        /// </summary>
        /// <param name="teamId">ID del equipo para obtener estadísticas individualizadas</param>
        /// <returns>Estadísticas detalladas de cada evaluación individual del equipo</returns>
        [HttpGet("TeamStrengthStatsIndividualized/{teamId}")]
        public async Task<ActionResult<ResponseContract<TeamStrengthStatisticsDto>>> GetTeamStrengthStatisticsIndividualized(Guid teamId)
        {
            if (!(await _access.CanViewTeamAsync(User, teamId, Ct))) return this.Denied<TeamStrengthStatisticsDto>();
            if (teamId == Guid.Empty)
            {
                return BadRequest(ResponseContract<TeamStrengthStatisticsDto>.Fail("Team ID debe ser un valor válido mayor a 0"));
            }

            var result = await _statisticsService.GetTeamStrengthStatisticsIndividualized(teamId);
            return Ok(result);
        }

        /// <summary>
        /// Obtiene estadísticas detalladas de un atleta específico
        /// </summary>
        /// <param name="athleteId">ID del atleta</param>
        /// <returns>Estadísticas detalladas del atleta</returns>
        [HttpGet("AthleteStats/{athleteId}")]
        public async Task<ActionResult<ResponseContract<List<StrengthTestSummaryDto>>>> GetAthleteStatistics(Guid athleteId)
        {
            if (!(await _access.CanViewAthleteAsync(User, athleteId, Ct))) return this.Denied<List<StrengthTestSummaryDto>>();
            if (athleteId == Guid.Empty)
            {
                return BadRequest(ResponseContract<List<StrengthTestSummaryDto>>.Fail("Athlete ID debe ser un valor válido mayor a 0"));
            }

            // Historial completo del atleta (antes se filtraban las 4 últimas de un entrenador
            // vacío y siempre salía en blanco).
            return Ok(await _statisticsService.GetAthleteStrengthHistory(athleteId));
        }

        /// <summary>
        /// Obtiene el resumen de estadísticas de todos los equipos
        /// </summary>
        /// <returns>Resumen de estadísticas por equipo</returns>
        [HttpGet("AllTeamsStats")]
        public Task<ActionResult<ResponseContract<List<TeamStrengthStatisticsDto>>>> GetAllTeamsStatistics()
        {
            // Este método necesitaría una implementación específica en el servicio
            // Por ahora retornamos un mensaje indicando que no está implementado
            return Task.FromResult<ActionResult<ResponseContract<List<TeamStrengthStatisticsDto>>>>(
                Ok(ResponseContract<List<TeamStrengthStatisticsDto>>.Fail("Endpoint no implementado aún"))
            );
        }

        /// <summary>
        /// Obtiene estadísticas comparativas entre equipos
        /// </summary>
        /// <param name="teamIds">Lista de IDs de equipos para comparar</param>
        /// <returns>Estadísticas comparativas entre los equipos especificados</returns>
        [HttpPost("CompareTeams")]
        public async Task<ActionResult<ResponseContract<List<TeamStrengthStatisticsDto>>>> CompareTeamStatistics([FromBody] List<Guid> teamIds)
        {
            foreach (var id in teamIds.Distinct())
                if (!await _access.CanViewTeamAsync(User, id, Ct)) return this.Denied<List<TeamStrengthStatisticsDto>>();
            if (!teamIds.Any())
            {
                return BadRequest(ResponseContract<List<TeamStrengthStatisticsDto>>.Fail("Se requiere al menos un Team ID"));
            }

            var results = new List<TeamStrengthStatisticsDto>();

            foreach (var teamId in teamIds.Distinct())
            {
                var teamStats = await _statisticsService.GetTeamStrengthStatistics(teamId);
                if (teamStats.Success && teamStats.Data != null)
                {
                    results.Add(teamStats.Data);
                }
            }

            if (!results.Any())
            {
                return NotFound(ResponseContract<List<TeamStrengthStatisticsDto>>.Fail("No se encontraron estadísticas para los equipos especificados"));
            }

            return Ok(ResponseContract<List<TeamStrengthStatisticsDto>>.Ok(results, $"Estadísticas comparativas obtenidas para {results.Count} equipos"));
        }

        /// <summary>
        /// Obtiene los indicadores principales para el dashboard
        /// </summary>
        /// <param name="coachId">ID del coach (opcional, si no se especifica obtiene datos globales)</param>
        /// <param name="teamId">ID del equipo (opcional)</param>
        /// <returns>Indicadores principales del dashboard</returns>
        [HttpGet("DashboardIndicators")]
        public async Task<ActionResult<ResponseContract<DashboardIndicatorsDto>>> GetDashboardIndicators([FromQuery] Guid? coachId = null, [FromQuery] Guid? teamId = null)
        {
            coachId = OwnCoach(coachId);
            if (!(teamId is not { } t || await _access.CanViewTeamAsync(User, t, Ct))) return this.Denied<DashboardIndicatorsDto>();
            var result = await _statisticsService.GetDashboardIndicators(coachId, teamId);
            return Ok(result);
        }

        /// <summary>
        /// Obtiene el dashboard completo con todos los datos
        /// </summary>
        /// <param name="coachId">ID del coach (opcional, si no se especifica obtiene datos globales)</param>
        /// <returns>Datos completos del dashboard</returns>
        [HttpGet("DashboardComplete")]
        public async Task<ActionResult<ResponseContract<DashboardCompleteDto>>> GetDashboardComplete([FromQuery] Guid? coachId = null)
        {
            coachId = OwnCoach(coachId);
            var result = await _statisticsService.GetDashboardComplete(coachId);
            return Ok(result);
        }

        /// <summary>
        /// Obtiene los atletas con mejor rendimiento (Top 5)
        /// </summary>
        /// <param name="coachId">ID del coach (opcional)</param>
        /// <param name="teamId">ID del equipo (opcional)</param>
        /// <param name="limit">Número de atletas a retornar (por defecto 5)</param>
        /// <returns>Lista de atletas con mejor rendimiento</returns>
        [HttpGet("TopPerformanceAthletes")]
        public async Task<ActionResult<ResponseContract<List<TopPerformanceAthleteDto>>>> GetTopPerformanceAthletes(
            [FromQuery] Guid? coachId = null,
            [FromQuery] Guid? teamId = null,
            [FromQuery] int limit = 5)
        {
            coachId = OwnCoach(coachId);
            if (!(teamId is not { } t || await _access.CanViewTeamAsync(User, t, Ct))) return this.Denied<List<TopPerformanceAthleteDto>>();
            if (limit <= 0 || limit > 20)
            {
                return BadRequest(ResponseContract<List<TopPerformanceAthleteDto>>.Fail("El límite debe estar entre 1 y 20"));
            }

            var result = await _statisticsService.GetTopPerformanceAthletes(coachId, teamId, limit);
            return Ok(result);
        }

        /// <summary>
        /// Obtiene las pruebas recientes
        /// </summary>
        /// <param name="coachId">ID del coach (opcional)</param>
        /// <param name="teamId">ID del equipo (opcional)</param>
        /// <param name="limit">Número de pruebas a retornar (por defecto 10)</param>
        /// <returns>Lista de pruebas recientes</returns>
        [HttpGet("RecentTests")]
        public async Task<ActionResult<ResponseContract<List<RecentTestDto>>>> GetRecentTests(
            [FromQuery] Guid? coachId = null,
            [FromQuery] Guid? teamId = null,
            [FromQuery] int limit = 10)
        {
            coachId = OwnCoach(coachId);
            if (!(teamId is not { } t || await _access.CanViewTeamAsync(User, t, Ct))) return this.Denied<List<RecentTestDto>>();
            if (limit <= 0 || limit > 50)
            {
                return BadRequest(ResponseContract<List<RecentTestDto>>.Fail("El límite debe estar entre 1 y 50"));
            }

            var result = await _statisticsService.GetRecentTests(coachId, teamId, limit);
            return Ok(result);
        }

        /// <summary>
        /// Obtiene las tareas pendientes
        /// </summary>
        /// <param name="coachId">ID del coach (opcional)</param>
        /// <param name="priority">Filtro por prioridad (opcional): "Alta", "Media", "Baja"</param>
        /// <returns>Lista de tareas pendientes</returns>
        [HttpGet("PendingTasks")]
        public async Task<ActionResult<ResponseContract<List<PendingTaskDto>>>> GetPendingTasks(
            [FromQuery] Guid? coachId = null,
            [FromQuery] string? priority = null)
        {
            coachId = OwnCoach(coachId);
            var result = await _statisticsService.GetPendingTasks(coachId, priority);
            return Ok(result);
        }

        /// <summary>
        /// Obtiene la evolución mensual de rendimiento
        /// </summary>
        /// <param name="coachId">ID del coach (opcional)</param>
        /// <param name="teamId">ID del equipo (opcional)</param>
        /// <param name="months">Número de meses hacia atrás a incluir (por defecto 12)</param>
        /// <returns>Datos de evolución mensual</returns>
        [HttpGet("MonthlyEvolution")]
        public async Task<ActionResult<ResponseContract<List<MonthlyEvolutionDto>>>> GetMonthlyEvolution(
            [FromQuery] Guid? coachId = null,
            [FromQuery] Guid? teamId = null,
            [FromQuery] int months = 12)
        {
            coachId = OwnCoach(coachId);
            if (!(teamId is not { } t || await _access.CanViewTeamAsync(User, t, Ct))) return this.Denied<List<MonthlyEvolutionDto>>();
            if (months <= 0 || months > 24)
            {
                return BadRequest(ResponseContract<List<MonthlyEvolutionDto>>.Fail("El número de meses debe estar entre 1 y 24"));
            }

            var result = await _statisticsService.GetMonthlyEvolution(coachId, teamId, months);
            return Ok(result);
        }

        /// <summary>
        /// Obtiene información de la próxima sesión programada
        /// </summary>
        /// <param name="coachId">ID del coach</param>
        /// <returns>Información de la próxima sesión</returns>
        [HttpGet("NextSession/{coachId}")]
        public async Task<ActionResult<ResponseContract<NextSessionInfo>>> GetNextSession(Guid coachId)
        {
            if (!(_access.IsSelfOrAdmin(User, coachId))) return this.Denied<NextSessionInfo>();
            if (coachId == Guid.Empty)
            {
                return BadRequest(ResponseContract<NextSessionInfo>.Fail("Coach ID debe ser un valor válido mayor a 0"));
            }

            var result = await _statisticsService.GetNextSession(coachId);
            return Ok(result);
        }

        /// <summary>
        /// Obtiene estadísticas resumidas por equipo para el coach
        /// </summary>
        /// <param name="coachId">ID del coach</param>
        /// <returns>Resumen de estadísticas por equipo</returns>
        [HttpGet("CoachTeamsOverview/{coachId}")]
        public async Task<ActionResult<ResponseContract<List<TeamOverviewDto>>>> GetCoachTeamsOverview(Guid coachId)
        {
            if (!(_access.IsSelfOrAdmin(User, coachId))) return this.Denied<List<TeamOverviewDto>>();
            if (coachId == Guid.Empty)
            {
                return BadRequest(ResponseContract<List<TeamOverviewDto>>.Fail("Coach ID debe ser un valor válido mayor a 0"));
            }

            var result = await _statisticsService.GetCoachTeamsOverview(coachId);
            return Ok(result);
        }

        // ==================== Cross-Statistics: SAREMAS+ & Macrociclo ====================

        /// <summary>
        /// Obtiene estadísticas SAREMAS+ por equipo
        /// </summary>
        [HttpGet("SaremasTeamStats/{teamId}")]
        public async Task<ActionResult<ResponseContract<SaremasTeamStatsDto>>> GetSaremasTeamStats(Guid teamId)
        {
            if (!(await _access.CanViewTeamAsync(User, teamId, Ct))) return this.Denied<SaremasTeamStatsDto>();
            if (teamId == Guid.Empty)
                return BadRequest(ResponseContract<SaremasTeamStatsDto>.Fail("Team ID debe ser un valor válido mayor a 0"));

            var result = await _statisticsService.GetSaremasTeamStats(teamId);
            return Ok(result);
        }

        /// <summary>
        /// Obtiene la evolución SAREMAS+ de un atleta a lo largo del tiempo
        /// </summary>
        [HttpGet("SaremasAthleteStats/{athleteId}")]
        public async Task<ActionResult<ResponseContract<SaremasAthleteEvolutionDto>>> GetSaremasAthleteStats(Guid athleteId)
        {
            if (!(await _access.CanViewAthleteAsync(User, athleteId, Ct))) return this.Denied<SaremasAthleteEvolutionDto>();
            if (athleteId == Guid.Empty)
                return BadRequest(ResponseContract<SaremasAthleteEvolutionDto>.Fail("Athlete ID debe ser un valor válido mayor a 0"));

            var result = await _statisticsService.GetSaremasAthleteStats(athleteId);
            return Ok(result);
        }

        /// <summary>
        /// Obtiene el progreso de un macrociclo (semana actual, evaluaciones realizadas)
        /// </summary>
        [HttpGet("MacrocycleProgress/{macrocycleId}")]
        public async Task<ActionResult<ResponseContract<MacrocycleProgressDto>>> GetMacrocycleProgress(Guid macrocycleId)
        {
            if (!(User.IsAdmin() || await _collab.CanViewAsync(User.GetUserId(), macrocycleId, Ct))) return this.Denied<MacrocycleProgressDto>();
            if (macrocycleId == Guid.Empty)
                return BadRequest(ResponseContract<MacrocycleProgressDto>.Fail("Macrocycle ID es requerido"));

            var result = await _statisticsService.GetMacrocycleProgress(macrocycleId);
            return Ok(result);
        }

        /// <summary>
        /// Dashboard unificado por atleta: Fuerza + Dirección + SAREMAS+ + Macrociclo
        /// </summary>
        [HttpGet("AthleteFullDashboard/{athleteId}")]
        public async Task<ActionResult<ResponseContract<AthleteFullDashboardDto>>> GetAthleteFullDashboard(Guid athleteId)
        {
            if (!(await _access.CanViewAthleteAsync(User, athleteId, Ct))) return this.Denied<AthleteFullDashboardDto>();
            if (athleteId == Guid.Empty)
                return BadRequest(ResponseContract<AthleteFullDashboardDto>.Fail("Athlete ID debe ser un valor válido mayor a 0"));

            var result = await _statisticsService.GetAthleteFullDashboard(athleteId);
            return Ok(result);
        }
    }
}
