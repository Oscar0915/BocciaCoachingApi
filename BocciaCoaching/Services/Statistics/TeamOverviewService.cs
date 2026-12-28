using System.Globalization;
using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Statistic;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Statistics
{
    public interface ITeamOverviewService
    {
        /// <summary>ES: Resumen transversal del equipo en los últimos <paramref name="days"/> días hasta <paramref name="today"/>.</summary>
        Task<ResponseContract<TeamStatsOverviewDto>> GetAsync(Guid teamId, int days, DateTime today, CancellationToken ct = default);

        /// <summary>
        /// ES: Resumen del rango [<paramref name="from"/>, <paramref name="to"/>]. Los datos "de los
        /// últimos 7 días" del semáforo y las alertas se miden hasta <paramref name="to"/>.
        /// </summary>
        Task<ResponseContract<TeamStatsOverviewDto>> GetRangeAsync(Guid teamId, DateTime from, DateTime to, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Cruza entrenamiento (sesiones, minutos, RPE, carga, aciertos), bienestar diario y las
    /// tres pruebas para el Resumen de Estadísticas. Carga = RPE del atleta × minutos (UA).
    /// </summary>
    public sealed class TeamOverviewService(ApplicationDbContext context, ILogger<TeamOverviewService> logger) : ITeamOverviewService
    {
        public static readonly int[] AllowedDays = { 30, 90, 180, 365 };
        /// <summary>ES: Rango máximo de un filtro de fechas: 2 años.</summary>
        public const int MaxRangeDays = 731;
        private const int SaremasMaxPerThrow = 5;
        private const int StaleEvaluationDays = 60;
        private static readonly CultureInfo Es = new("es-CO");
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private sealed record Session(Guid AthleteId, DateTime Date, string Status, int Duration, DateTime? Start, DateTime? End,
            int PausedSeconds, int? Rpe, int? PlannedRpe, Guid Id)
        {
            public bool Done => Status is "terminada" or "finalizada";
            public bool Cancelled => Status == "cancelada";
            public double Minutes => Start.HasValue && End.HasValue && End > Start
                ? Math.Max(0, (End.Value - Start.Value).TotalMinutes - PausedSeconds / 60.0)
                : Duration;
            public double? Load => Done && Rpe.HasValue ? Rpe.Value * Minutes : null;
        }

        private sealed record Well(Guid AthleteId, DateTime Date, double Score, string? Level);
        private sealed record Point(Guid AthleteId, DateTime Date, double Value);

        public Task<ResponseContract<TeamStatsOverviewDto>> GetAsync(Guid teamId, int days, DateTime today, CancellationToken ct = default)
        {
            if (!AllowedDays.Contains(days)) days = 90;
            return BuildAsync(teamId, today.Date.AddDays(-(days - 1)), today.Date, ct);
        }

        public Task<ResponseContract<TeamStatsOverviewDto>> GetRangeAsync(Guid teamId, DateTime from, DateTime to, CancellationToken ct = default)
        {
            if (from.Date > to.Date)
                return Task.FromResult(ResponseContract<TeamStatsOverviewDto>.Invalid("La fecha inicial debe ser anterior a la final."));
            if ((to.Date - from.Date).TotalDays + 1 > MaxRangeDays)
                return Task.FromResult(ResponseContract<TeamStatsOverviewDto>.Invalid("El rango puede ser de hasta 2 años."));
            return BuildAsync(teamId, from.Date, to.Date, ct);
        }

        /// <summary>ES: Arma el resumen del rango; <paramref name="today"/> es el último día del rango.</summary>
        private async Task<ResponseContract<TeamStatsOverviewDto>> BuildAsync(Guid teamId, DateTime from, DateTime today, CancellationToken ct)
        {
            try
            {
                var days = (today - from).Days + 1;
                var prevFrom = from.AddDays(-days);
                var loadFrom = Min(prevFrom, today.AddDays(-27));

                // ── Atletas del equipo ──
                var athletes = await context.TeamsUsers.AsNoTracking()
                    .Where(tu => tu.TeamId == teamId && tu.Status && tu.User != null &&
                                 tu.User.UserRoles!.Any(ur => ur.RolId == RoleIds.Athlete))
                    .Select(tu => new { tu.UserId, Name = ((tu.User!.FirstName ?? "") + " " + (tu.User.LastName ?? "")).Trim() })
                    .ToListAsync(ct);
                var names = athletes.GroupBy(a => a.UserId).ToDictionary(g => g.Key, g => string.IsNullOrWhiteSpace(g.First().Name) ? "Atleta" : g.First().Name);
                var ids = names.Keys.ToList();

                // ── Sesiones de entrenamiento ──
                var rawSessions = await context.TrainingSessions.AsNoTracking()
                    .Where(s => s.Microcycle != null && s.Microcycle.Macrocycle != null && s.Microcycle.Macrocycle.TeamId == teamId &&
                                s.Microcycle.EndDate >= loadFrom && s.Microcycle.StartDate <= today)
                    .Select(s => new
                    {
                        s.TrainingSessionId, s.DayOfWeek, s.Status, s.Duration, s.StartTime, s.EndTime, s.PausedSeconds,
                        s.AthleteRpe, s.PlannedRpe, MicroStart = s.Microcycle!.StartDate, AthleteId = s.Microcycle.Macrocycle!.AthleteId,
                    })
                    .ToListAsync(ct);
                var sessions = rawSessions
                    .Select(s => new Session(s.AthleteId, s.MicroStart.Date.AddDays(DayOffset(s.DayOfWeek)),
                        (s.Status ?? "").Trim().ToLowerInvariant(), s.Duration, s.StartTime, s.EndTime, s.PausedSeconds,
                        s.AthleteRpe, s.PlannedRpe, s.TrainingSessionId))
                    .Where(s => s.Date >= loadFrom && s.Date <= today && !s.Cancelled)
                    .ToList();
                // Vencidas = ya pasaron (o se hicieron); las de hoy sin hacer aún no cuentan como no realizadas.
                bool Due(Session s) => s.Done || s.Date < today;

                var doneIds = sessions.Where(s => s.Done && s.Date >= from).Select(s => s.Id).ToList();
                var hitsBySession = await context.SessionSections.AsNoTracking()
                    .Where(x => x.SessionPart != null && doneIds.Contains(x.SessionPart.TrainingSessionId) && x.Hits != null && x.NumberOfThrows > 0)
                    .GroupBy(x => x.SessionPart!.TrainingSessionId)
                    .Select(g => new { Id = g.Key, Hits = g.Sum(x => x.Hits!.Value), Throws = g.Sum(x => x.NumberOfThrows) })
                    .ToDictionaryAsync(x => x.Id, x => (x.Hits, x.Throws), ct);

                // ── Bienestar ──
                var wellness = (await context.DailyWellnessAssessments.AsNoTracking()
                        .Where(w => ids.Contains(w.AthleteId) && w.AssessmentDate >= prevFrom && w.AssessmentDate < today.AddDays(1) &&
                                    w.ScaleVersion == Models.Entities.DailyWellness.McLeanScaleVersion)
                        .Select(w => new { w.AthleteId, w.AssessmentDate, w.AverageScore, w.ReadinessLevel })
                        .ToListAsync(ct))
                    .Select(w => new Well(w.AthleteId, w.AssessmentDate.Date, w.AverageScore, w.ReadinessLevel))
                    .ToList();

                // ── Pruebas (todo el histórico del equipo para "último resultado") ──
                var strength = await context.StrengthStatistics.AsNoTracking()
                    .Where(s => s.AssessStrength != null && s.AssessStrength.TeamId == teamId && s.AssessStrength.State == "T")
                    .Select(s => new Point(s.AthleteId, s.AssessStrength!.EvaluationDate, s.EffectivenessPercentage))
                    .ToListAsync(ct);
                var direction = await context.DirectionStatistics.AsNoTracking()
                    .Where(s => s.AssessDirection != null && s.AssessDirection.TeamId == teamId && s.AssessDirection.State == "T")
                    .Select(s => new Point(s.AthleteId, s.AssessDirection!.EvaluationDate, s.EffectivenessPercentage))
                    .ToListAsync(ct);
                var saremasRaw = await context.SaremasThrows.AsNoTracking()
                    .Where(t => t.Status && t.SaremasEvaluation != null && t.SaremasEvaluation.TeamId == teamId && t.SaremasEvaluation.State == "Completed")
                    .GroupBy(t => new { t.AthleteId, t.SaremasEvalId, t.SaremasEvaluation!.EvaluationDate })
                    .Select(g => new { g.Key.AthleteId, g.Key.EvaluationDate, Sum = g.Sum(t => t.ScoreValue ?? t.ScoreObtained), Count = g.Count() })
                    .ToListAsync(ct);
                var saremas = saremasRaw.Where(r => r.Count > 0)
                    .Select(r => new Point(r.AthleteId, r.EvaluationDate, r.Sum * 100.0 / (r.Count * SaremasMaxPerThrow)))
                    .ToList();
                // Solo atletas actuales del equipo y hasta el final del rango.
                var endOfRange = today.AddDays(1);
                strength = strength.Where(p => names.ContainsKey(p.AthleteId) && p.Date < endOfRange).ToList();
                direction = direction.Where(p => names.ContainsKey(p.AthleteId) && p.Date < endOfRange).ToList();
                saremas = saremas.Where(p => names.ContainsKey(p.AthleteId) && p.Date < endOfRange).ToList();

                var dto = new TeamStatsOverviewDto
                {
                    TeamId = teamId,
                    From = from,
                    To = today,
                    Days = days,
                    BucketUnit = days <= 120 ? "semana" : "mes",
                };

                // ── Indicadores ──
                var inPeriod = sessions.Where(s => s.Date >= from).ToList();
                var inPrev = sessions.Where(s => s.Date >= prevFrom && s.Date < from).ToList();
                double? Compliance(IEnumerable<Session> l)
                {
                    var due = l.Where(Due).ToList();
                    return due.Count == 0 ? null : Round(due.Count(s => s.Done) * 100.0 / due.Count);
                }
                var periodWell = wellness.Where(w => w.Date >= from).ToList();
                var elapsedDays = (today - from).Days + 1;
                var loads = inPeriod.Where(s => s.Load.HasValue).Sum(s => s.Load!.Value);
                double? Avg(IEnumerable<Point> l, DateTime a, DateTime b)
                {
                    var v = l.Where(p => p.Date.Date >= a && p.Date.Date <= b).Select(p => p.Value).ToList();
                    return v.Count == 0 ? null : Round(v.Average());
                }
                var activeSince = today.AddDays(-29);
                var active = ids.Count(id =>
                    sessions.Any(s => s.AthleteId == id && s.Done && s.Date >= activeSince) ||
                    wellness.Any(w => w.AthleteId == id && w.Date >= activeSince) ||
                    strength.Concat(direction).Concat(saremas).Any(p => p.AthleteId == id && p.Date.Date >= activeSince));

                dto.Kpis = new OverviewKpisDto
                {
                    Athletes = ids.Count,
                    ActiveAthletes = active,
                    SessionsDone = inPeriod.Count(s => s.Done),
                    SessionsMissed = inPeriod.Count(s => Due(s) && !s.Done),
                    Compliance = Compliance(inPeriod),
                    CompliancePrevious = Compliance(inPrev),
                    Hours = Round(inPeriod.Where(s => s.Done).Sum(s => s.Minutes) / 60.0),
                    WeeklyLoad = ids.Count == 0 || loads <= 0 ? null : Round(loads / ids.Count / (elapsedDays / 7.0), 0),
                    Wellness = periodWell.Count == 0 ? null : Round(periodWell.Average(w => w.Score), 2),
                    WellnessResponse = ids.Count == 0 ? null : Round(Math.Min(100, periodWell.Select(w => (w.AthleteId, w.Date)).Distinct().Count() * 100.0 / (ids.Count * elapsedDays))),
                    Strength = Avg(strength, from, today),
                    StrengthPrevious = Avg(strength, prevFrom, from.AddDays(-1)),
                    Direction = Avg(direction, from, today),
                    DirectionPrevious = Avg(direction, prevFrom, from.AddDays(-1)),
                    Saremas = Avg(saremas, from, today),
                    SaremasPrevious = Avg(saremas, prevFrom, from.AddDays(-1)),
                };

                // ── Semáforo por atleta ──
                static Point? Last(IEnumerable<Point> l) => l.OrderByDescending(p => p.Date).FirstOrDefault();
                foreach (var id in ids)
                {
                    var mine = inPeriod.Where(s => s.AthleteId == id).ToList();
                    var acute = sessions.Where(s => s.AthleteId == id && s.Date > today.AddDays(-7) && s.Load.HasValue).Sum(s => s.Load!.Value);
                    var chronic = sessions.Where(s => s.AthleteId == id && s.Date > today.AddDays(-28) && s.Load.HasValue).Sum(s => s.Load!.Value) / 4.0;
                    var w7 = wellness.Where(w => w.AthleteId == id && w.Date > today.AddDays(-7)).ToList();
                    var ls = Last(strength.Where(p => p.AthleteId == id));
                    var ld = Last(direction.Where(p => p.AthleteId == id));
                    var lr = Last(saremas.Where(p => p.AthleteId == id));
                    var dates = new[] { ls?.Date, ld?.Date, lr?.Date }.Where(d => d.HasValue).Select(d => d!.Value).ToList();
                    dto.Athletes.Add(new OverviewAthleteDto
                    {
                        AthleteId = id,
                        Name = names[id],
                        Compliance = Compliance(mine),
                        SessionsDone = mine.Count(s => s.Done),
                        SessionsDue = mine.Count(Due),
                        Acwr = chronic > 0 ? Round(acute / chronic, 2) : null,
                        Wellness7 = w7.Count == 0 ? null : Round(w7.Average(w => w.Score), 2),
                        WellnessRed7 = w7.Count(w => w.Level == "Red"),
                        Strength = ls == null ? null : Round(ls.Value),
                        Direction = ld == null ? null : Round(ld.Value),
                        Saremas = lr == null ? null : Round(lr.Value),
                        LastEvaluation = dates.Count == 0 ? null : dates.Max(),
                    });
                }
                dto.Athletes = dto.Athletes.OrderBy(a => a.Name, StringComparer.Create(Es, true)).ToList();

                // ── Alertas ──
                foreach (var a in dto.Athletes)
                {
                    void Add(string level, string message, string code, Dictionary<string, string>? args = null) =>
                        dto.Alerts.Add(new OverviewAlertDto
                        {
                            Level = level, AthleteId = a.AthleteId, AthleteName = a.Name, Message = message,
                            Code = code, Args = args ?? new(),
                        });
                    if (a.WellnessRed7 >= 2)
                        Add("red", $"marcó riesgo en bienestar {a.WellnessRed7} de los últimos 7 días.", "wellnessRisk",
                            new() { ["n"] = a.WellnessRed7.ToString(Inv) });
                    if (a.Acwr is > 1.5)
                        Add("red", $"tiene una carga de la última semana {Fmt(a.Acwr.Value)} veces su promedio de 4 semanas: pico de carga.", "loadPeak",
                            new() { ["x"] = Math.Round(a.Acwr.Value, 1).ToString(Inv) });
                    if (a.SessionsDue >= 3 && a.Compliance is < 60)
                        Add("yellow", $"cumplió el {Fmt(a.Compliance!.Value, 0)} % de sus sesiones del período.", "lowCompliance",
                            new() { ["p"] = Math.Round(a.Compliance!.Value).ToString(Inv) });
                    if (a.LastEvaluation == null)
                        Add("yellow", "aún no tiene evaluaciones.", "noEvaluations");
                    else if ((today - a.LastEvaluation.Value.Date).TotalDays > StaleEvaluationDays)
                        Add("yellow", $"lleva {(int)(today - a.LastEvaluation.Value.Date).TotalDays} días sin evaluación.", "staleEvaluation",
                            new() { ["d"] = ((int)(today - a.LastEvaluation.Value.Date).TotalDays).ToString(Inv) });
                }

                // ── Mejorados: cambio dentro del período (o frente a la última previa) ──
                double? Change(List<Point> all, Guid id)
                {
                    var mine = all.Where(p => p.AthleteId == id).OrderBy(p => p.Date).ToList();
                    var inside = mine.Where(p => p.Date.Date >= from && p.Date.Date <= today).ToList();
                    if (inside.Count == 0) return null;
                    var before = mine.LastOrDefault(p => p.Date.Date < from);
                    var baseline = inside.Count >= 2 ? inside.First() : before;
                    return baseline == null ? null : Round(inside.Last().Value - baseline.Value);
                }
                dto.Improved = ids
                    .Select(id => new OverviewImprovedDto
                    {
                        AthleteId = id, Name = names[id],
                        Strength = Change(strength, id), Direction = Change(direction, id), Saremas = Change(saremas, id),
                    })
                    .Where(x => x.Strength.HasValue || x.Direction.HasValue || x.Saremas.HasValue)
                    .OrderByDescending(x => new[] { x.Strength, x.Direction, x.Saremas }.Where(v => v.HasValue).Average(v => v!.Value))
                    .ToList();
                foreach (var x in dto.Improved.Where(x => (x.Strength ?? 0) >= 5 || (x.Direction ?? 0) >= 5).Take(3))
                {
                    var best = (x.Strength ?? 0) >= (x.Direction ?? 0) ? ("fuerza", x.Strength!.Value) : ("dirección", x.Direction!.Value);
                    dto.Alerts.Add(new OverviewAlertDto
                    {
                        Level = "green", AthleteId = x.AthleteId, AthleteName = x.Name,
                        Message = $"mejoró {Fmt(best.Item2)} pts en {best.Item1} en el período.",
                        Code = "improved",
                        Args = new()
                        {
                            ["pts"] = Math.Round(best.Item2, 1).ToString(Inv),
                            ["test"] = best.Item1 == "fuerza" ? "strength" : "direction",
                        },
                    });
                }
                dto.Alerts = dto.Alerts
                    .OrderBy(a => a.Level switch { "red" => 0, "yellow" => 1, _ => 2 })
                    .ThenBy(a => a.AthleteName, StringComparer.Create(Es, true))
                    .Take(10)
                    .ToList();

                // ── Series por semana o por mes ──
                var buckets = BucketStarts(from, today, dto.BucketUnit);
                for (var i = 0; i < buckets.Count; i++)
                {
                    var start = buckets[i];
                    var end = i + 1 < buckets.Count ? buckets[i + 1] : today.AddDays(1);
                    var a = start < from ? from : start;
                    var ss = inPeriod.Where(s => s.Date >= a && s.Date < end).ToList();
                    var ww = periodWell.Where(w => w.Date >= a && w.Date < end).ToList();
                    var done = ss.Where(s => s.Done).ToList();
                    var span = (Min(end, today.AddDays(1)) - a).Days;
                    var hits = done.Where(s => hitsBySession.ContainsKey(s.Id)).Select(s => hitsBySession[s.Id]).ToList();
                    var load = done.Where(s => s.Load.HasValue).Sum(s => s.Load!.Value);
                    dto.Buckets.Add(new OverviewBucketDto
                    {
                        Start = start,
                        Label = dto.BucketUnit == "semana"
                            ? start.ToString("dd/MM", Es)
                            : Cap(start.ToString("MMM", Es).TrimEnd('.')),
                        SessionsDone = done.Count,
                        SessionsMissed = ss.Count(s => Due(s) && !s.Done),
                        LoadPerAthlete = ids.Count == 0 || load <= 0 ? null
                            : Round(load / ids.Count * (dto.BucketUnit == "semana" ? 1 : 7.0 / Math.Max(1, span)), 0),
                        WellnessGreen = ww.Count(w => w.Level == "Green"),
                        WellnessYellow = ww.Count(w => w.Level == "Yellow"),
                        WellnessRed = ww.Count(w => w.Level == "Red"),
                        WellnessResponse = ids.Count == 0 || span <= 0 ? null
                            : Round(Math.Min(100, ww.Select(w => (w.AthleteId, w.Date)).Distinct().Count() * 100.0 / (ids.Count * span))),
                        RpePlanned = done.Any(s => s.PlannedRpe.HasValue) ? Round(done.Where(s => s.PlannedRpe.HasValue).Average(s => s.PlannedRpe!.Value), 1) : null,
                        RpeReported = done.Any(s => s.Rpe.HasValue) ? Round(done.Where(s => s.Rpe.HasValue).Average(s => s.Rpe!.Value), 1) : null,
                        TrainingHits = hits.Sum(h => h.Throws) == 0 ? null : Round(hits.Sum(h => h.Hits) * 100.0 / hits.Sum(h => h.Throws)),
                    });
                }

                // ── Pruebas por mes (al menos los últimos 6 meses para ver tendencia) ──
                var monthFrom = new DateTime(Min(from, today.AddMonths(-5)).Year, Min(from, today.AddMonths(-5)).Month, 1);
                for (var m = monthFrom; m <= today; m = m.AddMonths(1))
                {
                    var next = m.AddMonths(1);
                    List<double> In(List<Point> l) => l.Where(p => p.Date >= m && p.Date < next).Select(p => p.Value).ToList();
                    var s = In(strength); var d = In(direction); var r = In(saremas);
                    dto.Months.Add(new OverviewMonthDto
                    {
                        Month = m,
                        Label = Cap(m.ToString("MMM", Es).TrimEnd('.')) + (m.Year != today.Year ? $" {m:yy}" : ""),
                        Strength = s.Count == 0 ? null : Round(s.Average()),
                        Direction = d.Count == 0 ? null : Round(d.Average()),
                        Saremas = r.Count == 0 ? null : Round(r.Average()),
                        StrengthCount = s.Count,
                        DirectionCount = d.Count,
                        SaremasCount = r.Count,
                    });
                }

                // ── Pruebas recientes ──
                dto.Recent = strength.Select(p => (p, "Fuerza"))
                    .Concat(direction.Select(p => (p, "Dirección")))
                    .Concat(saremas.Select(p => (p, "SAREMAS+")))
                    .OrderByDescending(x => x.p.Date)
                    .Take(8)
                    .Select(x => new OverviewRecentDto
                    {
                        Date = x.p.Date, AthleteId = x.p.AthleteId, AthleteName = names[x.p.AthleteId],
                        Test = x.Item2, Value = Round(x.p.Value),
                    })
                    .ToList();

                return ResponseContract<TeamStatsOverviewDto>.Ok(dto);
            }
            catch (Exception e)
            {
                logger.LogError(e, "Error al armar el resumen del equipo {TeamId}", teamId);
                return ResponseContract<TeamStatsOverviewDto>.Fail("No se pudo cargar el resumen del equipo.");
            }
        }

        /// <summary>ES: Inicio de cada semana (lunes) o mes que toca el período.</summary>
        public static List<DateTime> BucketStarts(DateTime from, DateTime to, string unit)
        {
            var list = new List<DateTime>();
            var d = unit == "semana"
                ? from.AddDays(-(((int)from.DayOfWeek + 6) % 7))
                : new DateTime(from.Year, from.Month, 1);
            while (d <= to)
            {
                list.Add(d);
                d = unit == "semana" ? d.AddDays(7) : d.AddMonths(1);
            }
            return list;
        }

        private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;
        private static double Round(double v, int decimals = 1) => Math.Round(v, decimals);
        private static string Fmt(double v, int decimals = 1) => v.ToString("0." + new string('#', decimals), Es);
        private static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0], Es) + s[1..];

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
