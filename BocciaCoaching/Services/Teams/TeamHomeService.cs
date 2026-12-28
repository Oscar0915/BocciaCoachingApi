using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Team;
using BocciaCoaching.Services.Interfaces;
using BocciaCoaching.Services.Wellness;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.TeamHome
{
    public interface ITeamHomeService
    {
        Task<ResponseContract<TeamHomeDto>> GetAsync(WellnessRequester requester, Guid teamId, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Resumen del equipo para el inicio del entrenador: atletas, bienestar de hoy, evaluaciones
    /// (abiertas, recientes y su ritmo), rendimiento por atleta, planificación en curso, próximos
    /// eventos y sesiones de la semana. Solo lectura y con proyecciones (sin lanzamientos ni fotos).
    /// </summary>
    public sealed class TeamHomeService(
        ApplicationDbContext context,
        IWellnessService wellnessService,
        TimeProvider timeProvider,
        ILogger<TeamHomeService> logger) : ITeamHomeService
    {
        private const int StrengthThrows = 36;
        private const int DirectionThrows = 36;
        private const int SaremasThrows = 28;
        private const int SaremasMaxPerThrow = 5;

        public async Task<ResponseContract<TeamHomeDto>> GetAsync(WellnessRequester requester, Guid teamId, CancellationToken ct = default)
        {
            try
            {
                var team = await context.Teams.AsNoTracking()
                    .Where(t => t.TeamId == teamId)
                    .Select(t => new { t.TeamId, t.NameTeam, t.Country, t.CoachId })
                    .FirstOrDefaultAsync(ct);
                if (team is null)
                    return ResponseContract<TeamHomeDto>.NotFound("El equipo no existe.");

                var isCoach = team.CoachId == requester.UserId ||
                              await context.TeamsUsers.AnyAsync(c => c.TeamId == teamId && c.UserId == requester.UserId && c.Status &&
                                                                     c.User!.UserRoles!.Any(ur => ur.RolId == RoleIds.Coach), ct);
                if (!requester.IsAdmin && !isCoach)
                    return ResponseContract<TeamHomeDto>.Forbidden("Solo el entrenador del equipo puede ver este resumen.");

                var today = TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), requester.TimeZone).Date;

                var home = new TeamHomeDto
                {
                    TeamId = team.TeamId,
                    TeamName = team.NameTeam ?? string.Empty,
                    Country = team.Country,
                    Today = today,
                    GeneratedAt = DateTime.UtcNow,
                };

                // ── Atletas ──
                var athletes = await context.TeamsUsers.AsNoTracking()
                    .Where(tu => tu.TeamId == teamId && tu.Status && tu.User != null &&
                                 tu.User.UserRoles!.Any(ur => ur.RolId == RoleIds.Athlete))
                    .Select(tu => new
                    {
                        tu.UserId,
                        Name = ((tu.User!.FirstName ?? "") + " " + (tu.User.LastName ?? "")).Trim(),
                        tu.User.Category,
                    })
                    .Distinct()
                    .ToListAsync(ct);
                var athleteIds = athletes.Select(a => a.UserId).ToList();
                var names = athletes.GroupBy(a => a.UserId).ToDictionary(g => g.Key, g => g.First().Name);

                home.Athletes = new TeamHomeAthletesDto
                {
                    Total = athleteIds.Count,
                    ByCategory = athletes
                        .GroupBy(a => string.IsNullOrWhiteSpace(a.Category) ? "Sin categoría" : a.Category!.Trim().ToUpperInvariant())
                        .Select(g => new TeamHomeCountDto { Label = g.Key, Count = g.Count() })
                        .OrderBy(c => c.Label == "Sin categoría" ? 1 : 0).ThenBy(c => c.Label)
                        .ToList(),
                };

                home.Wellness = await WellnessAsync(requester, teamId, today, ct);
                home.Evaluations = await EvaluationsAsync(teamId, today, ct);
                home.Performance = await PerformanceAsync(teamId, athletes.Select(a => (a.UserId, a.Name, a.Category)).ToList(), today, ct);
                home.Planning = await PlanningAsync(teamId, today, ct);
                home.Sessions = await SessionsAsync(teamId, today, ct);

                return ResponseContract<TeamHomeDto>.Ok(home, "Resumen del equipo");
            }
            catch (Exception e)
            {
                logger.LogError(e, "Error al armar el inicio del equipo {TeamId}", teamId);
                return ResponseContract<TeamHomeDto>.Fail("No se pudo cargar el resumen del equipo.");
            }
        }

        // ── Bienestar (reutiliza el resumen oficial del módulo) ─────────────

        private async Task<TeamHomeWellnessDto> WellnessAsync(WellnessRequester requester, Guid teamId, DateTime today, CancellationToken ct)
        {
            var result = await wellnessService.GetTeamSummaryAsync(requester, teamId, today, ct);
            if (!result.Success || result.Data is null)
                return new TeamHomeWellnessDto { Available = false };

            var s = result.Data;
            return new TeamHomeWellnessDto
            {
                Available = true,
                Total = s.TotalAthletes,
                Completed = s.Completed,
                Pending = s.Pending,
                Green = s.Green,
                Yellow = s.Yellow,
                Red = s.Red,
                AverageScore = s.Assessments.Count == 0 ? null : Math.Round(s.Assessments.Average(a => a.AverageScore), 2),
                Alerts = s.Assessments
                    .Where(a => a.ReadinessLevel is "Red" or "Yellow")
                    .Take(6)
                    .Select(a => new TeamHomeWellnessAlertDto
                    {
                        AthleteId = a.AthleteId,
                        AthleteName = a.AthleteName ?? string.Empty,
                        ReadinessLevel = a.ReadinessLevel ?? string.Empty,
                        TotalScore = a.TotalScore,
                        Observations = a.Observations,
                    })
                    .ToList(),
                PendingAthletes = s.PendingAthletes
                    .Take(8)
                    .Select(p => new TeamHomeAthleteRefDto { AthleteId = p.AthleteId, AthleteName = p.AthleteName ?? string.Empty })
                    .ToList(),
            };
        }

        // ── Evaluaciones ───────────────────────────────────────────────────

        private async Task<TeamHomeEvaluationsDto> EvaluationsAsync(Guid teamId, DateTime today, CancellationToken ct)
        {
            var from30 = today.AddDays(-30);
            var from60 = today.AddDays(-60);

            var strength = await context.AssessStrengths.AsNoTracking()
                .Where(a => a.TeamId == teamId && (a.State == "T" || a.State == "A"))
                .Select(a => new EvalRow(a.AssessStrengthId, "fuerza", a.Description, a.EvaluationDate, a.State == "A"))
                .ToListAsync(ct);
            var direction = await context.AssessDirections.AsNoTracking()
                .Where(a => a.TeamId == teamId && (a.State == "T" || a.State == "A"))
                .Select(a => new EvalRow(a.AssessDirectionId, "direccion", a.Description, a.EvaluationDate, a.State == "A"))
                .ToListAsync(ct);
            var saremas = await context.SaremasEvaluations.AsNoTracking()
                .Where(a => a.TeamId == teamId && (a.State == "Completed" || a.State == "Active"))
                .Select(a => new EvalRow(a.SaremasEvaluationId, "saremas", a.Description, a.EvaluationDate, a.State == "Active"))
                .ToListAsync(ct);

            var all = strength.Concat(direction).Concat(saremas).ToList();
            var done = all.Where(e => !e.Active).ToList();

            var dto = new TeamHomeEvaluationsDto
            {
                CompletedTotal = done.Count,
                CompletedLast30Days = done.Count(e => e.Date.Date > from30),
                CompletedPrevious30Days = done.Count(e => e.Date.Date > from60 && e.Date.Date <= from30),
                LastEvaluationDate = done.Count == 0 ? null : done.Max(e => e.Date),
            };

            // Abiertas: atletas asignados y lanzamientos registrados.
            foreach (var e in all.Where(e => e.Active).OrderByDescending(e => e.Date))
            {
                int athletes, throwsDone, perAthlete;
                switch (e.Kind)
                {
                    case "fuerza":
                        athletes = await context.AthletesToEvaluated.CountAsync(x => x.AssessStrengthId == e.Id, ct);
                        throwsDone = await context.EvaluationDetailStrengths.CountAsync(x => x.AssessStrengthId == e.Id && x.Status, ct);
                        perAthlete = StrengthThrows;
                        break;
                    case "direccion":
                        athletes = await context.AthletesToEvaluatedDirection.CountAsync(x => x.AssessDirectionId == e.Id, ct);
                        throwsDone = await context.EvaluationDetailDirections.CountAsync(x => x.AssessDirectionId == e.Id && x.Status, ct);
                        perAthlete = DirectionThrows;
                        break;
                    default:
                        athletes = await context.SaremasAthleteEvaluations.CountAsync(x => x.SaremasEvalId == e.Id, ct);
                        throwsDone = await context.SaremasThrows.CountAsync(x => x.SaremasEvalId == e.Id && x.Status, ct);
                        perAthlete = SaremasThrows;
                        break;
                }
                dto.Active.Add(new TeamHomeActiveEvaluationDto
                {
                    EvaluationId = e.Id,
                    Kind = e.Kind,
                    Description = e.Description ?? string.Empty,
                    EvaluationDate = e.Date,
                    Athletes = athletes,
                    ThrowsDone = throwsDone,
                    TotalThrows = Math.Max(athletes, 1) * perAthlete,
                });
            }

            // Recientes con el promedio del equipo.
            foreach (var e in done.OrderByDescending(e => e.Date).Take(5))
            {
                double? avg;
                int athletes;
                switch (e.Kind)
                {
                    case "fuerza":
                    {
                        var rows = await context.StrengthStatistics.Where(s => s.AssessStrengthId == e.Id)
                            .Select(s => s.EffectivenessPercentage).ToListAsync(ct);
                        athletes = rows.Count;
                        avg = rows.Count == 0 ? null : rows.Average();
                        break;
                    }
                    case "direccion":
                    {
                        var rows = await context.DirectionStatistics.Where(s => s.AssessDirectionId == e.Id)
                            .Select(s => s.EffectivenessPercentage).ToListAsync(ct);
                        athletes = rows.Count;
                        avg = rows.Count == 0 ? null : rows.Average();
                        break;
                    }
                    default:
                    {
                        var rows = await context.SaremasThrows.Where(t => t.SaremasEvalId == e.Id && t.Status)
                            .GroupBy(t => t.AthleteId)
                            .Select(g => new { Sum = g.Sum(t => t.ScoreValue ?? t.ScoreObtained), Count = g.Count() })
                            .ToListAsync(ct);
                        athletes = rows.Count;
                        avg = rows.Count == 0 ? null
                            : rows.Average(r => r.Count == 0 ? 0 : r.Sum * 100.0 / (r.Count * SaremasMaxPerThrow));
                        break;
                    }
                }
                dto.Recent.Add(new TeamHomeRecentEvaluationDto
                {
                    EvaluationId = e.Id,
                    Kind = e.Kind,
                    Description = e.Description ?? string.Empty,
                    EvaluationDate = e.Date,
                    Athletes = athletes,
                    Average = avg is null ? null : Math.Round(avg.Value, 1),
                });
            }

            return dto;
        }

        private sealed record EvalRow(Guid Id, string Kind, string? Description, DateTime Date, bool Active);

        // ── Rendimiento por atleta ─────────────────────────────────────────

        private async Task<TeamHomePerformanceDto> PerformanceAsync(
            Guid teamId, List<(Guid Id, string Name, string? Category)> athletes, DateTime today, CancellationToken ct)
        {
            var since = today.AddYears(-1);

            var strength = await context.StrengthStatistics.AsNoTracking()
                .Where(s => s.AssessStrength != null && s.AssessStrength.TeamId == teamId && s.AssessStrength.EvaluationDate >= since)
                .Select(s => new Point(s.AthleteId, s.AssessStrength!.EvaluationDate, s.EffectivenessPercentage))
                .ToListAsync(ct);
            var direction = await context.DirectionStatistics.AsNoTracking()
                .Where(s => s.AssessDirection != null && s.AssessDirection.TeamId == teamId && s.AssessDirection.EvaluationDate >= since)
                .Select(s => new Point(s.AthleteId, s.AssessDirection!.EvaluationDate, s.EffectivenessPercentage))
                .ToListAsync(ct);
            var saremasRaw = await context.SaremasThrows.AsNoTracking()
                .Where(t => t.Status && t.SaremasEvaluation != null && t.SaremasEvaluation.TeamId == teamId &&
                            t.SaremasEvaluation.State == "Completed" && t.SaremasEvaluation.EvaluationDate >= since)
                .GroupBy(t => new { t.AthleteId, t.SaremasEvalId, t.SaremasEvaluation!.EvaluationDate })
                .Select(g => new { g.Key.AthleteId, g.Key.EvaluationDate, Sum = g.Sum(t => t.ScoreValue ?? t.ScoreObtained), Count = g.Count() })
                .ToListAsync(ct);
            var saremas = saremasRaw
                .Select(r => new Point(r.AthleteId, r.EvaluationDate, r.Count == 0 ? 0 : r.Sum * 100.0 / (r.Count * SaremasMaxPerThrow)))
                .ToList();

            static (double? Last, double? Trend, DateTime? Date) Latest(IEnumerable<Point> points)
            {
                var ordered = points.OrderByDescending(p => p.Date).ToList();
                if (ordered.Count == 0) return (null, null, null);
                var last = ordered[0].Value;
                double? trend = ordered.Count > 1 ? Math.Round(last - ordered[1].Value, 1) : null;
                return (Math.Round(last, 1), trend, ordered[0].Date);
            }

            var rows = new List<TeamHomeAthletePerformanceDto>();
            foreach (var a in athletes.GroupBy(x => x.Id).Select(g => g.First()))
            {
                var s = Latest(strength.Where(p => p.AthleteId == a.Id));
                var d = Latest(direction.Where(p => p.AthleteId == a.Id));
                var r = Latest(saremas.Where(p => p.AthleteId == a.Id));
                var values = new[] { s.Last, d.Last, r.Last }.Where(v => v.HasValue).Select(v => v!.Value).ToList();
                var dates = new[] { s.Date, d.Date, r.Date }.Where(v => v.HasValue).Select(v => v!.Value).ToList();
                rows.Add(new TeamHomeAthletePerformanceDto
                {
                    AthleteId = a.Id,
                    AthleteName = a.Name,
                    Category = a.Category,
                    Strength = s.Last,
                    StrengthTrend = s.Trend,
                    Direction = d.Last,
                    DirectionTrend = d.Trend,
                    Saremas = r.Last,
                    SaremasTrend = r.Trend,
                    Overall = values.Count == 0 ? null : Math.Round(values.Average(), 1),
                    LastEvaluationDate = dates.Count == 0 ? null : dates.Max(),
                });
            }

            double? Avg(Func<TeamHomeAthletePerformanceDto, double?> pick)
            {
                var v = rows.Select(pick).Where(x => x.HasValue).Select(x => x!.Value).ToList();
                return v.Count == 0 ? null : Math.Round(v.Average(), 1);
            }

            return new TeamHomePerformanceDto
            {
                StrengthAverage = Avg(r => r.Strength),
                DirectionAverage = Avg(r => r.Direction),
                SaremasAverage = Avg(r => r.Saremas),
                Athletes = rows
                    .OrderByDescending(r => r.Overall.HasValue)
                    .ThenByDescending(r => r.Overall)
                    .ThenBy(r => r.AthleteName)
                    .ToList(),
            };
        }

        private sealed record Point(Guid AthleteId, DateTime Date, double Value);

        // ── Planificación ──────────────────────────────────────────────────

        private async Task<TeamHomePlanningDto> PlanningAsync(Guid teamId, DateTime today, CancellationToken ct)
        {
            var tomorrow = today.AddDays(1);
            var macros = await context.Macrocycles.AsNoTracking()
                .Where(m => m.TeamId == teamId && m.StartDate < tomorrow && m.EndDate >= today)
                .OrderBy(m => m.EndDate)
                .Select(m => new
                {
                    m.MacrocycleId,
                    m.Name,
                    m.AthleteName,
                    m.StartDate,
                    m.EndDate,
                    TotalWeeks = m.Microcycles.Count,
                    Current = m.Microcycles
                        .Where(mc => mc.StartDate < tomorrow && mc.EndDate >= today)
                        .Select(mc => new { mc.Number, mc.PeriodName, mc.MesocycleName, mc.Type })
                        .FirstOrDefault(),
                })
                .Take(10)
                .ToListAsync(ct);

            var horizon = today.AddDays(120);
            var events = await context.MacrocycleEvents.AsNoTracking()
                .Where(e => e.Macrocycle != null && e.Macrocycle.TeamId == teamId && e.EndDate >= today && e.StartDate <= horizon)
                .OrderBy(e => e.StartDate)
                .Select(e => new { e.Name, e.Type, e.StartDate, e.EndDate, e.Location, AthleteName = e.Macrocycle!.AthleteName })
                .Take(60)
                .ToListAsync(ct);

            return new TeamHomePlanningDto
            {
                ActiveMacrocycles = macros.Select(m => new TeamHomeMacrocycleDto
                {
                    MacrocycleId = m.MacrocycleId,
                    Name = m.Name,
                    AthleteName = m.AthleteName,
                    StartDate = m.StartDate,
                    EndDate = m.EndDate,
                    TotalWeeks = m.TotalWeeks,
                    CurrentWeek = m.Current?.Number ?? Math.Max(1, (int)((today - m.StartDate.Date).TotalDays / 7) + 1),
                    PeriodName = m.Current?.PeriodName,
                    MesocycleName = m.Current?.MesocycleName,
                    MicrocycleType = m.Current?.Type,
                }).ToList(),
                // Un mismo evento suele repetirse en el macrociclo de cada atleta: se agrupa.
                UpcomingEvents = events
                    .GroupBy(e => new { Name = e.Name.Trim().ToLowerInvariant(), Start = e.StartDate.Date })
                    .Select(g => new TeamHomeEventDto
                    {
                        Name = g.First().Name,
                        Type = g.First().Type,
                        StartDate = g.First().StartDate,
                        EndDate = g.Max(x => x.EndDate),
                        Location = g.Select(x => x.Location).FirstOrDefault(l => !string.IsNullOrWhiteSpace(l)),
                        DaysLeft = Math.Max(0, (int)(g.Key.Start - today).TotalDays),
                        Athletes = g.Select(x => x.AthleteName).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToList(),
                    })
                    .OrderBy(e => e.StartDate)
                    .Take(5)
                    .ToList(),
            };
        }

        // ── Sesiones de la semana ──────────────────────────────────────────

        private async Task<TeamHomeSessionsDto> SessionsAsync(Guid teamId, DateTime today, CancellationToken ct)
        {
            var tomorrow = today.AddDays(1);
            var sessions = await context.TrainingSessions.AsNoTracking()
                .Where(s => s.Microcycle != null && s.Microcycle.Macrocycle != null &&
                            s.Microcycle.Macrocycle.TeamId == teamId &&
                            s.Microcycle.StartDate < tomorrow && s.Microcycle.EndDate >= today)
                .Select(s => new
                {
                    s.TrainingSessionId,
                    s.DayOfWeek,
                    s.Status,
                    s.Duration,
                    MicroStart = s.Microcycle!.StartDate,
                    MicroType = s.Microcycle.Type,
                    AthleteId = s.Microcycle.Macrocycle!.AthleteId,
                    AthleteName = s.Microcycle.Macrocycle.AthleteName,
                    MacroName = s.Microcycle.Macrocycle.Name,
                })
                .ToListAsync(ct);

            static bool Done(string? status) => (status ?? "").Trim().ToLowerInvariant() is "terminada" or "finalizada";
            var todays = sessions.Where(s => s.MicroStart.Date.AddDays(DayOffset(s.DayOfWeek)) == today).ToList();

            return new TeamHomeSessionsDto
            {
                WeekPlanned = sessions.Count(s => (s.Status ?? "").ToLowerInvariant() != "cancelada"),
                WeekCompleted = sessions.Count(s => Done(s.Status)),
                TodayPlanned = todays.Count,
                Today = todays
                    .OrderBy(s => s.AthleteName)
                    .Take(8)
                    .Select(s => new TeamHomeSessionDto
                    {
                        TrainingSessionId = s.TrainingSessionId,
                        AthleteId = s.AthleteId,
                        AthleteName = s.AthleteName,
                        MacrocycleName = s.MacroName,
                        Status = s.Status,
                        Duration = s.Duration,
                        MicrocycleType = s.MicroType,
                    })
                    .ToList(),
            };
        }

        private static int DayOffset(string? day) => (day ?? "").Trim().ToLowerInvariant() switch
        {
            "lunes" => 0,
            "martes" => 1,
            "miercoles" or "miércoles" => 2,
            "jueves" => 3,
            "viernes" => 4,
            "sabado" or "sábado" => 5,
            "domingo" => 6,
            _ => 0,
        };
    }
}
