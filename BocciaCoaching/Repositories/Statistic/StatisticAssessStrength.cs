using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Statistic;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Repositories.Statistic.Interfce;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Repositories.Statistic;

/// <summary>
/// ES: Estadísticas de la prueba de control de fuerza.
///
/// Reglas (corregidas):
/// - El atleta de cada resultado es <c>StrengthStatistics.AthleteId</c>. Antes se cruzaba con
///   <c>AthletesToEvaluated</c> solo por evaluación, lo que asignaba a cada atleta los resultados
///   de todos los demás y fallaba si esa tabla no existía.
/// - Estados reales: A = activa, T = terminada, C = cancelada (antes se filtraba por
///   "FINALIZADA", "En progreso" o "Pendiente", que nunca existen, y por eso las evaluaciones
///   terminadas no salían).
/// - Si un atleta tiene varias filas de estadísticas para la misma evaluación (reenvío del
///   lanzamiento 36) se cuenta una sola.
/// - Los porcentajes se guardan en escala 0-100 (ver <see cref="StrengthStatsCalculator"/>).
/// </summary>
public class StatisticAssessStrength(ApplicationDbContext context) : IStatisticAssessStrength
{
    private static readonly string[] CancelledStates = ["C", "Cancelled"];
    private static readonly string[] PendingStates = ["A", "Active"];

    private sealed class StatRow
    {
        public StrengthStatistics Stat { get; set; } = null!;
        public AssessStrength Eval { get; set; } = null!;
        public string AthleteName { get; set; } = string.Empty;
        public string? TeamName { get; set; }
    }

    /// <summary>Resultados de evaluaciones no canceladas, con atleta y equipo.</summary>
    private IQueryable<StatRow> StatRows(Guid? coachId = null, Guid? teamId = null)
    {
        var rows =
            from ss in context.StrengthStatistics.AsNoTracking()
            join ast in context.AssessStrengths.AsNoTracking() on ss.AssessStrengthId equals ast.AssessStrengthId
            join u in context.Users.AsNoTracking() on ss.AthleteId equals u.UserId
            join t in context.Teams.AsNoTracking() on ast.TeamId equals t.TeamId into teams
            from t in teams.DefaultIfEmpty()
            where !CancelledStates.Contains(ast.State!)
            select new StatRow
            {
                Stat = ss,
                Eval = ast,
                AthleteName = (u.FirstName ?? "") + " " + (u.LastName ?? ""),
                TeamName = t != null ? t.NameTeam : null
            };

        if (teamId is { } team && team != Guid.Empty)
            rows = rows.Where(r => r.Eval.TeamId == team);

        if (coachId is { } coach && coach != Guid.Empty)
            rows = rows.Where(r => r.Eval.CoachId == coach
                                   || context.Teams.Any(t => t.TeamId == r.Eval.TeamId && t.CoachId == coach));

        return rows;
    }

    /// <summary>Una fila por (evaluación, atleta).</summary>
    private static List<StatRow> Distinct(IEnumerable<StatRow> rows) => rows
        .GroupBy(r => (r.Stat.AssessStrengthId, r.Stat.AthleteId))
        .Select(g => g.First())
        .ToList();

    private static AthleteStatisticsDto ToDto(StatRow r) => new()
    {
        AthleteId = r.Stat.AthleteId,
        AthleteName = r.AthleteName.Trim(),
        AssessStrengthId = r.Stat.AssessStrengthId,
        EvaluationDate = r.Eval.EvaluationDate,
        EffectivenessPercentage = r.Stat.EffectivenessPercentage,
        AccuracyPercentage = r.Stat.AccuracyPercentage,
        EffectiveThrow = r.Stat.EffectiveThrow,
        FailedThrow = r.Stat.FailedThrow,
        ShortThrow = r.Stat.ShortThrow,
        MediumThrow = r.Stat.MediumThrow,
        LongThrow = r.Stat.LongThrow,
        ShortEffectivenessPercentage = r.Stat.ShortEffectivenessPercentage,
        MediumEffectivenessPercentage = r.Stat.MediumEffectivenessPercentage,
        LongEffectivenessPercentage = r.Stat.LongEffectivenessPercentage,
        ShortThrowAccuracy = r.Stat.ShortThrowAccuracy,
        MediumThrowAccuracy = r.Stat.MediumThrowAccuracy,
        LongThrowAccuracy = r.Stat.LongThrowAccuracy,
        ShortAccuracyPercentage = r.Stat.ShortAccuracyPercentage,
        MediumAccuracyPercentage = r.Stat.MediumAccuracyPercentage,
        LongAccuracyPercentage = r.Stat.LongAccuracyPercentage
    };

    private static TeamAverageStatisticsDto Averages(List<AthleteStatisticsDto> a)
    {
        var avg = new TeamAverageStatisticsDto();
        if (a.Count == 0) return avg;
        avg.AverageEffectivenessPercentage = Math.Round(a.Average(x => x.EffectivenessPercentage), 2);
        avg.AverageAccuracyPercentage = Math.Round(a.Average(x => x.AccuracyPercentage), 2);
        avg.AverageEffectiveThrow = a.Average(x => x.EffectiveThrow);
        avg.AverageFailedThrow = a.Average(x => x.FailedThrow);
        avg.AverageShortThrow = a.Average(x => x.ShortThrow);
        avg.AverageMediumThrow = a.Average(x => x.MediumThrow);
        avg.AverageLongThrow = a.Average(x => x.LongThrow);
        avg.AverageShortEffectivenessPercentage = Math.Round(a.Average(x => x.ShortEffectivenessPercentage), 2);
        avg.AverageMediumEffectivenessPercentage = Math.Round(a.Average(x => x.MediumEffectivenessPercentage), 2);
        avg.AverageLongEffectivenessPercentage = Math.Round(a.Average(x => x.LongEffectivenessPercentage), 2);
        avg.AverageShortAccuracyPercentage = Math.Round(a.Average(x => x.ShortAccuracyPercentage), 2);
        avg.AverageMediumAccuracyPercentage = Math.Round(a.Average(x => x.MediumAccuracyPercentage), 2);
        avg.AverageLongAccuracyPercentage = Math.Round(a.Average(x => x.LongAccuracyPercentage), 2);
        avg.TotalAthletes = a.Select(x => x.AthleteId).Distinct().Count();
        return avg;
    }

    private static string StateLabel(string? state) => state switch
    {
        "A" or "Active" => "Activa",
        "T" or "Completed" => "Terminada",
        "C" or "Cancelled" => "Cancelada",
        _ => state ?? "Terminada"
    };

    // ════════════════════════════════════════════════════════════════════

    public async Task<ResponseContract<List<StrengthTestSummaryDto>>> GetRecentStatistics(Guid coachId, Guid teamId)
    {
        var rows = await StatRows(coachId, teamId)
            .OrderByDescending(r => r.Eval.EvaluationDate)
            .Take(40)
            .ToListAsync();

        var data = Distinct(rows).Take(4).Select(ToSummary).ToList();
        return ResponseContract<List<StrengthTestSummaryDto>>.Ok(data, "Obtenido correctamente");
    }

    /// <summary>Historial de la prueba de fuerza de un atleta (de la más antigua a la más reciente).</summary>
    public async Task<ResponseContract<List<StrengthTestSummaryDto>>> GetAthleteStrengthHistory(Guid athleteId)
    {
        var rows = await StatRows()
            .Where(r => r.Stat.AthleteId == athleteId)
            .OrderBy(r => r.Eval.EvaluationDate)
            .ToListAsync();

        var data = Distinct(rows).Select(ToSummary).ToList();
        return ResponseContract<List<StrengthTestSummaryDto>>.Ok(data, "Estadísticas del atleta obtenidas correctamente");
    }

    private static StrengthTestSummaryDto ToSummary(StatRow r) => new()
    {
        NameAthlete = r.AthleteName.Trim(),
        AthleteId = r.Stat.AthleteId,
        EffectivenessPercentage = r.Stat.EffectivenessPercentage,
        AccuracyPercentage = r.Stat.AccuracyPercentage,
        AssessStrengthId = r.Stat.AssessStrengthId,
        StrengthStatisticsId = r.Stat.StrengthStatisticsId,
        EvaluationDate = r.Eval.EvaluationDate
    };

    public async Task<ResponseContract<TeamStrengthStatisticsDto>> GetTeamStrengthStatistics(Guid teamId)
    {
        try
        {
            var team = await context.Teams.AsNoTracking()
                .Where(t => t.TeamId == teamId)
                .Select(t => new { t.TeamId, t.NameTeam })
                .FirstOrDefaultAsync();
            if (team == null)
                return ResponseContract<TeamStrengthStatisticsDto>.Fail("Equipo no encontrado");

            var rows = await StatRows(teamId: teamId)
                .OrderByDescending(r => r.Eval.EvaluationDate)
                .ToListAsync();
            var athletes = Distinct(rows).Select(ToDto).ToList();

            return ResponseContract<TeamStrengthStatisticsDto>.Ok(new TeamStrengthStatisticsDto
            {
                TeamId = team.TeamId,
                TeamName = team.NameTeam ?? "Sin nombre",
                Athletes = athletes,
                TeamAverages = Averages(athletes)
            }, "Estadísticas obtenidas correctamente");
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
            return ResponseContract<TeamStrengthStatisticsDto>.Fail("Error al obtener las estadísticas. Intenta nuevamente.");
        }
    }

    public async Task<ResponseContract<object>> GetTeamEvaluationsDebug(Guid teamId)
    {
        try
        {
            var team = await context.Teams.AsNoTracking()
                .Where(t => t.TeamId == teamId)
                .Select(t => new { t.TeamId, t.NameTeam, t.Status, t.CoachId })
                .FirstOrDefaultAsync();

            var evaluations = await context.AssessStrengths.AsNoTracking()
                .Where(a => a.TeamId == teamId)
                .Select(a => new { a.AssessStrengthId, a.EvaluationDate, a.Description, a.State, a.TeamId })
                .OrderBy(a => a.EvaluationDate)
                .ToListAsync();
            var ids = evaluations.Select(e => e.AssessStrengthId).ToList();

            var throwsPerAthlete = await context.EvaluationDetailStrengths.AsNoTracking()
                .Where(d => ids.Contains(d.AssessStrengthId))
                .GroupBy(d => new { d.AssessStrengthId, d.AthleteId })
                .Select(g => new { g.Key.AssessStrengthId, g.Key.AthleteId, Throws = g.Count(), MaxOrder = g.Max(x => x.ThrowOrder) })
                .ToListAsync();

            var statistics = await context.StrengthStatistics.AsNoTracking()
                .Where(s => ids.Contains(s.AssessStrengthId))
                .Select(s => new { s.StrengthStatisticsId, s.AssessStrengthId, s.AthleteId, s.EffectivenessPercentage, s.AccuracyPercentage })
                .ToListAsync();

            return ResponseContract<object>.Ok(new
            {
                Team = team,
                EvaluationsCount = evaluations.Count,
                Evaluations = evaluations,
                ThrowsPerAthlete = throwsPerAthlete,
                StatisticsCount = statistics.Count,
                Statistics = statistics,
                Summary = new
                {
                    TotalEvaluations = evaluations.Count,
                    FinishedEvaluations = evaluations.Count(e => e.State is "T" or "Completed"),
                    ActiveEvaluations = evaluations.Count(e => e.State is "A" or "Active"),
                    CancelledEvaluations = evaluations.Count(e => e.State is "C" or "Cancelled"),
                    AthletesWithStatistics = statistics.Select(s => s.AthleteId).Distinct().Count(),
                    AthletesWithAllThrows = throwsPerAthlete.Count(t => t.Throws >= StrengthStatsCalculator.TotalThrows)
                }
            }, "Información de depuración obtenida correctamente");
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
            return ResponseContract<object>.Fail("Error al obtener información de depuración. Intenta nuevamente.");
        }
    }

    /// <summary>
    /// Igual que <see cref="GetTeamStrengthStatistics"/>, pero agrega a los atletas que aún no
    /// tienen estadísticas guardadas (evaluaciones en curso) calculándolas con los lanzamientos
    /// registrados.
    /// </summary>
    public async Task<ResponseContract<TeamStrengthStatisticsDto>> GetTeamStrengthStatisticsIndividualized(Guid teamId)
    {
        try
        {
            var baseResult = await GetTeamStrengthStatistics(teamId);
            if (!baseResult.Success || baseResult.Data is null)
                return baseResult;

            var athletes = baseResult.Data.Athletes;
            var withStats = athletes.Select(a => (a.AssessStrengthId, a.AthleteId)).ToHashSet();

            var evaluations = await context.AssessStrengths.AsNoTracking()
                .Where(a => a.TeamId == teamId && !CancelledStates.Contains(a.State!))
                .Select(a => new { a.AssessStrengthId, a.EvaluationDate })
                .ToListAsync();
            var ids = evaluations.Select(e => e.AssessStrengthId).ToList();

            var details = await context.EvaluationDetailStrengths.AsNoTracking()
                .Where(d => ids.Contains(d.AssessStrengthId))
                .Select(d => new { d.AssessStrengthId, d.AthleteId, d.TargetDistance, d.ScoreObtained })
                .ToListAsync();

            var missing = details
                .GroupBy(d => (d.AssessStrengthId, d.AthleteId))
                .Where(g => !withStats.Contains(g.Key))
                .ToList();

            if (missing.Count > 0)
            {
                var athleteIds = missing.Select(m => m.Key.AthleteId).Distinct().ToList();
                var names = await context.Users.AsNoTracking()
                    .Where(u => athleteIds.Contains(u.UserId))
                    .Select(u => new { u.UserId, Name = (u.FirstName ?? "") + " " + (u.LastName ?? "") })
                    .ToDictionaryAsync(u => u.UserId, u => u.Name.Trim());

                foreach (var g in missing)
                {
                    var stat = new StrengthStatistics();
                    StrengthStatsCalculator.Fill(stat, g.Select(d => (d.TargetDistance, d.ScoreObtained)).ToList());
                    var row = new StatRow
                    {
                        Stat = stat,
                        Eval = new AssessStrength
                        {
                            AssessStrengthId = g.Key.AssessStrengthId,
                            EvaluationDate = evaluations.First(e => e.AssessStrengthId == g.Key.AssessStrengthId).EvaluationDate
                        },
                        AthleteName = $"{names.GetValueOrDefault(g.Key.AthleteId, "Atleta")} (en curso)"
                    };
                    stat.AssessStrengthId = g.Key.AssessStrengthId;
                    stat.AthleteId = g.Key.AthleteId;
                    athletes.Add(ToDto(row));
                }
            }

            baseResult.Data.Athletes = athletes.OrderByDescending(a => a.EvaluationDate).ToList();
            baseResult.Data.TeamAverages = Averages(baseResult.Data.Athletes);
            return ResponseContract<TeamStrengthStatisticsDto>.Ok(baseResult.Data,
                $"Estadísticas individualizadas obtenidas - {baseResult.Data.Athletes.Count} registros encontrados");
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
            return ResponseContract<TeamStrengthStatisticsDto>.Fail("Error al obtener las estadísticas individualizadas. Intenta nuevamente.");
        }
    }

    public async Task<ResponseContract<DashboardIndicatorsDto>> GetDashboardIndicators(Guid? coachId, Guid? teamId)
    {
        try
        {
            // Atletas: los del equipo (o de los equipos del entrenador) con rol atleta.
            var teamUsers = context.TeamsUsers.AsNoTracking().Where(tu => tu.Status);
            if (teamId is { } tId && tId != Guid.Empty)
                teamUsers = teamUsers.Where(tu => tu.TeamId == tId);
            else if (coachId is { } cId && cId != Guid.Empty)
                teamUsers = teamUsers.Where(tu => context.Teams.Any(t => t.TeamId == tu.TeamId && t.CoachId == cId));

            var totalAthletes = await teamUsers
                .Where(tu => context.UserRoles.Any(ur => ur.UserId == tu.UserId && ur.RolId == RoleIds.Athlete))
                .Select(tu => tu.UserId).Distinct().CountAsync();

            // Atletas activos: con lanzamientos de fuerza en los últimos 30 días.
            var recentDate = DateTime.UtcNow.AddDays(-30);
            var evals = context.AssessStrengths.AsNoTracking().AsQueryable();
            if (teamId is { } t2 && t2 != Guid.Empty) evals = evals.Where(a => a.TeamId == t2);
            if (coachId is { } c2 && c2 != Guid.Empty)
                evals = evals.Where(a => a.CoachId == c2 || context.Teams.Any(t => t.TeamId == a.TeamId && t.CoachId == c2));

            var activeAthletes = await context.EvaluationDetailStrengths.AsNoTracking()
                .Where(d => evals.Any(a => a.AssessStrengthId == d.AssessStrengthId && a.CreatedAt >= recentDate))
                .Select(d => d.AthleteId).Distinct().CountAsync();

            var stats = StatRows(coachId, teamId);
            var completedTests = await stats
                .Select(r => new { r.Stat.AssessStrengthId, r.Stat.AthleteId }).Distinct().CountAsync();
            var averageEffectiveness = await stats.AverageAsync(r => (double?)r.Stat.EffectivenessPercentage) ?? 0;
            var pendingTasks = await evals.CountAsync(a => PendingStates.Contains(a.State!));

            return ResponseContract<DashboardIndicatorsDto>.Ok(new DashboardIndicatorsDto
            {
                TotalAthletes = totalAthletes,
                ActiveAthletes = activeAthletes,
                CompletedTests = completedTests,
                GeneralAverage = Math.Round(averageEffectiveness, 2),
                PendingTasks = pendingTasks,
                NextSession = new NextSessionInfo
                {
                    SessionDate = DateTime.Now.AddDays(1),
                    SessionTime = "15:00",
                    TeamName = "Próxima sesión programada",
                    TeamId = teamId ?? Guid.Empty,
                    SessionType = "Entrenamiento"
                }
            }, "Indicadores del dashboard obtenidos correctamente");
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
            return ResponseContract<DashboardIndicatorsDto>.Fail("Error al obtener indicadores del dashboard: " + e.Message);
        }
    }

    public async Task<ResponseContract<DashboardCompleteDto>> GetDashboardComplete(Guid? coachId)
    {
        try
        {
            var indicators = await GetDashboardIndicators(coachId, null);
            var topAthletes = await GetTopPerformanceAthletes(coachId, null, 5);
            var recentTests = await GetRecentTests(coachId, null, 10);
            var pendingTasks = await GetPendingTasks(coachId, null);
            var monthlyEvolution = await GetMonthlyEvolution(coachId, null, 12);

            return ResponseContract<DashboardCompleteDto>.Ok(new DashboardCompleteDto
            {
                Indicators = indicators.Data,
                TopPerformanceAthletes = topAthletes.Data,
                RecentTests = recentTests.Data,
                PendingTasks = pendingTasks.Data,
                MonthlyEvolution = monthlyEvolution.Data
            }, "Dashboard completo obtenido correctamente");
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
            return ResponseContract<DashboardCompleteDto>.Fail("Error al obtener dashboard completo: " + e.Message);
        }
    }

    public async Task<ResponseContract<List<TopPerformanceAthleteDto>>> GetTopPerformanceAthletes(Guid? coachId, Guid? teamId, int limit)
    {
        try
        {
            var rows = Distinct(await StatRows(coachId, teamId).ToListAsync());
            var data = rows
                .GroupBy(r => r.Stat.AthleteId)
                .Select(g =>
                {
                    var latest = g.OrderByDescending(r => r.Eval.EvaluationDate).First();
                    return new TopPerformanceAthleteDto
                    {
                        AthleteId = g.Key,
                        AthleteName = latest.AthleteName.Trim(),
                        PerformanceScore = Math.Round(g.Average(r => r.Stat.EffectivenessPercentage), 2),
                        TeamName = latest.TeamName ?? "Sin equipo",
                        LastEvaluationDate = latest.Eval.EvaluationDate
                    };
                })
                .OrderByDescending(x => x.PerformanceScore)
                .Take(limit)
                .ToList();

            return ResponseContract<List<TopPerformanceAthleteDto>>.Ok(data, "Top " + limit + " atletas obtenidos correctamente");
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
            return ResponseContract<List<TopPerformanceAthleteDto>>.Fail("Error al obtener top atletas: " + e.Message);
        }
    }

    public async Task<ResponseContract<List<RecentTestDto>>> GetRecentTests(Guid? coachId, Guid? teamId, int limit)
    {
        try
        {
            var rows = await StatRows(coachId, teamId)
                .OrderByDescending(r => r.Eval.EvaluationDate)
                .Take(limit * 3)
                .ToListAsync();

            var data = Distinct(rows)
                .Take(limit)
                .Select(r => new RecentTestDto
                {
                    TestId = r.Stat.StrengthStatisticsId,
                    AthleteName = r.AthleteName.Trim(),
                    TestType = "Control de fuerza",
                    Score = r.Stat.EffectivenessPercentage,
                    TestDate = r.Eval.EvaluationDate,
                    Status = StateLabel(r.Eval.State)
                })
                .ToList();

            return ResponseContract<List<RecentTestDto>>.Ok(data, "Últimas " + limit + " pruebas obtenidas correctamente");
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
            return ResponseContract<List<RecentTestDto>>.Fail("Error al obtener pruebas recientes: " + e.Message);
        }
    }

    public async Task<ResponseContract<List<PendingTaskDto>>> GetPendingTasks(Guid? coachId, string? priority)
    {
        try
        {
            var query = from ast in context.AssessStrengths.AsNoTracking()
                        join t in context.Teams.AsNoTracking() on ast.TeamId equals t.TeamId
                        where PendingStates.Contains(ast.State!)
                        select new { ast, t };

            if (coachId is { } c && c != Guid.Empty)
                query = query.Where(x => x.t.CoachId == c || x.ast.CoachId == c);

            var data = await query
                .Select(x => new PendingTaskDto
                {
                    TaskId = x.ast.AssessStrengthId,
                    TaskDescription = "Terminar la evaluación de fuerza de " + (x.t.NameTeam ?? "equipo"),
                    Priority = "Media",
                    DueDate = x.ast.CreatedAt.AddDays(7),
                    TaskType = "Evaluación",
                    AssignedTo = "Coach ID: " + x.t.CoachId.ToString()
                })
                .ToListAsync();

            if (!string.IsNullOrEmpty(priority))
                data = data.Where(x => x.Priority.Equals(priority, StringComparison.OrdinalIgnoreCase)).ToList();

            return ResponseContract<List<PendingTaskDto>>.Ok(data, data.Count + " tareas pendientes encontradas");
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
            return ResponseContract<List<PendingTaskDto>>.Fail("Error al obtener tareas pendientes: " + e.Message);
        }
    }

    public async Task<ResponseContract<List<MonthlyEvolutionDto>>> GetMonthlyEvolution(Guid? coachId, Guid? teamId, int months)
    {
        try
        {
            var startDate = DateTime.Now.AddMonths(-months);
            var rows = Distinct(await StatRows(coachId, teamId)
                .Where(r => r.Eval.EvaluationDate >= startDate)
                .ToListAsync());

            var monthlyData = rows
                .GroupBy(r => new { r.Eval.EvaluationDate.Year, r.Eval.EvaluationDate.Month })
                .Select(g => new MonthlyEvolutionDto
                {
                    Month = g.Key.Month.ToString("00") + "/" + g.Key.Year,
                    AveragePerformance = Math.Round(g.Average(r => r.Stat.EffectivenessPercentage), 2),
                    TestsCount = g.Count(),
                    PeriodStart = new DateTime(g.Key.Year, g.Key.Month, 1),
                    PeriodEnd = new DateTime(g.Key.Year, g.Key.Month, DateTime.DaysInMonth(g.Key.Year, g.Key.Month))
                })
                .OrderBy(x => x.PeriodStart)
                .ToList();

            return ResponseContract<List<MonthlyEvolutionDto>>.Ok(monthlyData, "Evolución de " + monthlyData.Count + " meses obtenida");
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
            return ResponseContract<List<MonthlyEvolutionDto>>.Fail("Error al obtener evolución mensual: " + e.Message);
        }
    }

    public async Task<ResponseContract<NextSessionInfo>> GetNextSession(Guid coachId)
    {
        try
        {
            var nextTeam = await context.Teams.AsNoTracking().FirstOrDefaultAsync(t => t.CoachId == coachId);
            return ResponseContract<NextSessionInfo>.Ok(new NextSessionInfo
            {
                SessionDate = DateTime.Now.AddDays(1),
                SessionTime = "15:00",
                TeamName = nextTeam?.NameTeam ?? "Sin equipo asignado",
                TeamId = nextTeam?.TeamId ?? Guid.Empty,
                SessionType = "Entrenamiento"
            }, "Próxima sesión obtenida");
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
            return ResponseContract<NextSessionInfo>.Fail("Error al obtener próxima sesión. Intenta nuevamente.");
        }
    }

    public async Task<ResponseContract<List<TeamOverviewDto>>> GetCoachTeamsOverview(Guid coachId)
    {
        try
        {
            var teams = await context.Teams.AsNoTracking().Where(t => t.CoachId == coachId).ToListAsync();
            var overviews = new List<TeamOverviewDto>();
            var recentDate = DateTime.UtcNow.AddDays(-30);

            foreach (var team in teams)
            {
                var athletesCount = await context.TeamsUsers.AsNoTracking()
                    .Where(tu => tu.TeamId == team.TeamId && tu.Status
                                 && context.UserRoles.Any(ur => ur.UserId == tu.UserId && ur.RolId == RoleIds.Athlete))
                    .Select(tu => tu.UserId).Distinct().CountAsync();

                var activeAthletes = await context.EvaluationDetailStrengths.AsNoTracking()
                    .Where(d => context.AssessStrengths.Any(a => a.AssessStrengthId == d.AssessStrengthId
                                                                 && a.TeamId == team.TeamId && a.CreatedAt >= recentDate))
                    .Select(d => d.AthleteId).Distinct().CountAsync();

                var stats = StatRows(teamId: team.TeamId);
                var completedTests = await stats.Select(r => new { r.Stat.AssessStrengthId, r.Stat.AthleteId }).Distinct().CountAsync();
                var averagePerformance = await stats.AverageAsync(r => (double?)r.Stat.EffectivenessPercentage) ?? 0;

                var lastTestDate = await context.AssessStrengths.AsNoTracking()
                    .Where(a => a.TeamId == team.TeamId)
                    .MaxAsync(a => (DateTime?)a.EvaluationDate);

                var pendingEvaluations = await context.AssessStrengths.AsNoTracking()
                    .CountAsync(a => a.TeamId == team.TeamId && PendingStates.Contains(a.State!));

                overviews.Add(new TeamOverviewDto
                {
                    TeamId = team.TeamId,
                    TeamName = team.NameTeam ?? "Sin nombre",
                    TotalAthletes = athletesCount,
                    ActiveAthletes = activeAthletes,
                    CompletedTests = completedTests,
                    AveragePerformance = Math.Round(averagePerformance, 2),
                    LastTestDate = lastTestDate,
                    PendingEvaluations = pendingEvaluations,
                    Status = team.Status != false ? "Activo" : "Inactivo"
                });
            }

            return ResponseContract<List<TeamOverviewDto>>.Ok(overviews, "Resumen de " + overviews.Count + " equipos obtenido");
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
            return ResponseContract<List<TeamOverviewDto>>.Fail("Error al obtener resumen de equipos: " + e.Message);
        }
    }
}
