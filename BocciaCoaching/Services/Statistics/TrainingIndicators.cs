using System.Globalization;
using System.Text;
using BocciaCoaching.Data;
using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Planning;
using BocciaCoaching.Utils;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Models.DTO.Statistic
{
    /// <summary>ES: Lanzamientos planificados, hechos y acertados.</summary>
    public class TrainingVolumeDto
    {
        /// <summary>ES: Lanzamientos planificados en las tandas.</summary>
        public int Planned { get; set; }
        /// <summary>ES: Lanzamientos de las tandas terminadas.</summary>
        public int Done { get; set; }
        /// <summary>ES: Lanzamientos de tandas terminadas en las que se registraron aciertos.</summary>
        public int Scored { get; set; }
        public int Hits { get; set; }
        public int SetsPlanned { get; set; }
        public int SetsDone { get; set; }

        /// <summary>ES: % de aciertos sobre los lanzamientos con aciertos registrados (null si no hay).</summary>
        public double? Effectiveness => Scored > 0 ? Math.Round(Hits * 100.0 / Scored, 1) : null;

        /// <summary>ES: % de lanzamientos hechos sobre los planificados.</summary>
        public double? Compliance => Planned > 0 ? Math.Round(Done * 100.0 / Planned, 1) : null;

        public void Add(int planned, bool done, int? hits)
        {
            Planned += planned;
            SetsPlanned++;
            if (!done) return;
            Done += planned;
            SetsDone++;
            if (hits is { } h)
            {
                Scored += planned;
                Hits += Math.Min(h, planned);
            }
        }
    }

    public class TrainingExerciseDto : TrainingVolumeDto
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
    }

    public class TrainingComponentDto : TrainingVolumeDto
    {
        /// <summary>ES: propulsion | saremas | 2x1 | escenarios | otros</summary>
        public string Key { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public List<TrainingExerciseDto> Exercises { get; set; } = new();
    }

    public class TrainingAthleteRowDto : TrainingVolumeDto
    {
        public Guid AthleteId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Image { get; set; }
        public int Sessions { get; set; }
        public int SessionsDone { get; set; }
        public double? AvgRpe { get; set; }

        /// <summary>ES: Efectividad por componente (clave → %).</summary>
        public Dictionary<string, double?> EffectivenessByComponent { get; set; } = new();
        /// <summary>ES: Lanzamientos hechos por componente.</summary>
        public Dictionary<string, int> DoneByComponent { get; set; } = new();
    }

    public class TrainingWeekDto : TrainingVolumeDto
    {
        /// <summary>ES: Lunes de la semana.</summary>
        public DateTime WeekStart { get; set; }
        public Dictionary<string, double?> EffectivenessByComponent { get; set; } = new();
    }

    public class TrainingIndicatorsDto
    {
        public Guid? TeamId { get; set; }
        public Guid? AthleteId { get; set; }
        public string? AthleteName { get; set; }
        public DateTime From { get; set; }
        public DateTime To { get; set; }

        public int Sessions { get; set; }
        public int SessionsDone { get; set; }
        public int Athletes { get; set; }
        public double? AvgRpe { get; set; }
        public TrainingVolumeDto Total { get; set; } = new();

        public List<TrainingComponentDto> Components { get; set; } = new();
        public List<TrainingAthleteRowDto> AthleteRows { get; set; } = new();
        public List<TrainingWeekDto> Weeks { get; set; } = new();

        /// <summary>ES: Atletas del equipo para el filtro.</summary>
        public List<TrainingAthleteOptionDto> AthleteOptions { get; set; } = new();
        public TrainingAnalysisDto Analysis { get; set; } = new();
    }

    /// <summary>ES: Un corte del análisis (por distancia, cajón, mano...): volumen y aciertos.</summary>
    public class TrainingGroupDto : TrainingVolumeDto
    {
        public string Key { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        /// <summary>ES: Sesiones hechas (solo en el corte por día de la semana).</summary>
        public int Sessions { get; set; }
    }

    public class TrainingRpeWeekDto
    {
        public DateTime WeekStart { get; set; }
        public double? PlannedRpe { get; set; }
        public double? ReportedRpe { get; set; }
        public double? StartFatigue { get; set; }
        public double? EndFatigue { get; set; }
    }

    /// <summary>ES: Análisis de los ejercicios del período según su montaje y su momento.</summary>
    public class TrainingAnalysisDto
    {
        public double Minutes { get; set; }
        /// <summary>ES: Carga semanal media por atleta (RPE × minutos, UA).</summary>
        public double? WeeklyLoad { get; set; }
        public double? AvgPlannedRpe { get; set; }
        public double? AvgSatisfaction { get; set; }
        public List<TrainingGroupDto> ByRange { get; set; } = new();
        public List<TrainingGroupDto> ByMeters { get; set; } = new();
        public List<TrainingGroupDto> ByBox { get; set; } = new();
        public List<TrainingGroupDto> ByHand { get; set; } = new();
        public List<TrainingGroupDto> ByColor { get; set; } = new();
        public List<TrainingGroupDto> ByModality { get; set; } = new();
        public List<TrainingGroupDto> ByDiagonal { get; set; } = new();
        /// <summary>ES: Inicio, mitad y final de la sesión (por el orden de los ejercicios).</summary>
        public List<TrainingGroupDto> BySessionMoment { get; set; } = new();
        /// <summary>ES: Lunes a domingo, con las sesiones hechas de cada día.</summary>
        public List<TrainingGroupDto> ByWeekday { get; set; } = new();
        /// <summary>ES: Series con meta de aciertos: reached | minimum | missed.</summary>
        public int GoalsReached { get; set; }
        public int GoalsMinimum { get; set; }
        public int GoalsMissed { get; set; }
        /// <summary>ES: Series con aciertos del atleta y del entrenador.</summary>
        public int ValidatedSets { get; set; }
        public int ValidatedThrows { get; set; }
        public int ValidatedAthleteHits { get; set; }
        public int ValidatedCoachHits { get; set; }
        public List<TrainingRpeWeekDto> RpeWeeks { get; set; } = new();
    }

    public class TrainingAthleteOptionDto
    {
        public Guid AthleteId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Image { get; set; }
    }
}

namespace BocciaCoaching.Services.Statistics
{
    using BocciaCoaching.Models.DTO.Statistic;

    public interface ITrainingIndicatorsService
    {
        Task<ResponseContract<TrainingIndicatorsDto>> GetAsync(Guid requesterId, bool isAdmin, Guid? teamId, Guid? athleteId,
            DateTime? from, DateTime? to, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Indicadores de entrenamiento por componente técnico (Propulsión, SAREMAS+, 2x1 y
    /// Escenarios de juego) a partir de las tandas de las sesiones: volumen planificado y hecho,
    /// cumplimiento y efectividad (aciertos), por ejercicio, por atleta y por semana.
    /// </summary>
    public sealed class TrainingIndicatorsService(ApplicationDbContext db, ITechnicalCatalogService catalog)
        : ITrainingIndicatorsService
    {
        public const string Other = "otros";

        public async Task<ResponseContract<TrainingIndicatorsDto>> GetAsync(Guid requesterId, bool isAdmin, Guid? teamId,
            Guid? athleteId, DateTime? from, DateTime? to, CancellationToken ct = default)
        {
            var end = (to ?? DateTime.Today).Date;
            var start = (from ?? end.AddDays(-7 * 12 + 1)).Date;
            if (start > end) (start, end) = (end, start);
            if ((end - start).TotalDays > 400) start = end.AddDays(-400);

            // ── Quién puede ver qué ─────────────────────────────────────
            var options = new List<TrainingAthleteOptionDto>();
            List<Guid> athleteIds;
            if (teamId is { } tid)
            {
                var team = await db.Teams.AsNoTracking().Where(t => t.TeamId == tid)
                    .Select(t => new { t.CoachId }).FirstOrDefaultAsync(ct);
                if (team == null) return ResponseContract<TrainingIndicatorsDto>.NotFound("El equipo no existe.");

                var isCoachOfTeam = team.CoachId == requesterId || await db.TeamsUsers.AnyAsync(tu =>
                    tu.TeamId == tid && tu.UserId == requesterId &&
                    tu.User!.UserRoles!.Any(ur => ur.RolId == RoleIds.Coach), ct);
                var isSelf = athleteId == requesterId;
                if (!isAdmin && !isCoachOfTeam && !isSelf)
                    return ResponseContract<TrainingIndicatorsDto>.Forbidden("Solo los entrenadores del equipo ven sus indicadores.");

                options = await db.TeamsUsers.AsNoTracking()
                    .Where(tu => tu.TeamId == tid && tu.Status &&
                                 tu.User!.UserRoles!.Any(ur => ur.RolId == RoleIds.Athlete))
                    .Select(tu => new TrainingAthleteOptionDto
                    {
                        AthleteId = tu.UserId,
                        Name = ((tu.User!.FirstName ?? "") + " " + (tu.User.LastName ?? "")).Trim(),
                        Image = tu.User.Image,
                    })
                    .ToListAsync(ct);
                options = options.GroupBy(o => o.AthleteId).Select(g => g.First()).OrderBy(o => o.Name).ToList();

                if (athleteId is { } aid)
                {
                    if (!options.Any(o => o.AthleteId == aid))
                        return ResponseContract<TrainingIndicatorsDto>.NotFound("El atleta no pertenece al equipo.");
                    athleteIds = new() { aid };
                }
                else
                {
                    if (!isAdmin && !isCoachOfTeam)
                        return ResponseContract<TrainingIndicatorsDto>.Forbidden("Elige tu propio usuario.");
                    athleteIds = options.Select(o => o.AthleteId).ToList();
                }
            }
            else
            {
                // Sin equipo: solo los propios (atleta) o un atleta que entrene el usuario.
                var aid = athleteId ?? requesterId;
                if (!isAdmin && aid != requesterId &&
                    // (si el atleta salió del equipo del macro, quien lo hizo ya no lo ve)
                    !await db.Macrocycles.AnyAsync(m => m.AthleteId == aid && m.CoachId == requesterId &&
                                                       db.TeamsUsers.Any(tu => tu.TeamId == m.TeamId && tu.UserId == aid), ct))
                    return ResponseContract<TrainingIndicatorsDto>.Forbidden("No puedes ver los indicadores de este atleta.");
                athleteIds = new() { aid };
            }

            var names = await catalog.GetNamesAsync(ct);

            // ── Sesiones del periodo ────────────────────────────────────
            var microFrom = start.AddDays(-6);
            var sessions = await db.TrainingSessions.AsNoTracking()
                .Where(s => athleteIds.Contains(s.Microcycle!.Macrocycle!.AthleteId) &&
                            s.Microcycle.StartDate >= microFrom && s.Microcycle.StartDate <= end)
                .Select(s => new
                {
                    s.TrainingSessionId,
                    s.Status,
                    s.DayOfWeek,
                    s.AthleteRpe,
                    s.PlannedRpe,
                    s.StartFatigueRpe,
                    s.EndFatigueRpe,
                    s.AthleteSatisfaction,
                    s.StartTime,
                    s.EndTime,
                    s.PausedSeconds,
                    s.Duration,
                    MicroStart = s.Microcycle!.StartDate,
                    AthleteId = s.Microcycle.Macrocycle!.AthleteId,
                    Parts = s.Parts.Where(p => p.QuizId == null).OrderBy(p => p.Order).Select(p => new
                    {
                        p.Name,
                        Sections = p.Sections.OrderBy(x => x.CreatedAt).Select(x => new
                        {
                            x.Name, x.NumberOfThrows, x.Status, x.Hits, x.CoachHits, x.Modality, x.Box, x.BallColor,
                            x.Distance, x.Meters, x.RightHandPercent, x.IsOwnDiagonal, x.GoalMode, x.MinHits, x.TargetHits,
                            x.EndTime,
                        }).ToList(),
                    }).ToList(),
                })
                .ToListAsync(ct);

            var people = await db.Users.AsNoTracking()
                .Where(u => athleteIds.Contains(u.UserId))
                .Select(u => new { u.UserId, Name = ((u.FirstName ?? "") + " " + (u.LastName ?? "")).Trim(), u.Image })
                .ToDictionaryAsync(u => u.UserId, ct);

            var result = new TrainingIndicatorsDto
            {
                TeamId = teamId,
                AthleteId = athleteId,
                AthleteName = athleteId is { } a && people.TryGetValue(a, out var p0) ? p0.Name : null,
                From = start,
                To = end,
                AthleteOptions = options,
            };

            var components = new Dictionary<string, TrainingComponentDto>();
            var exercises = new Dictionary<(string, string), TrainingExerciseDto>();
            var rows = new Dictionary<Guid, (TrainingAthleteRowDto Row, Dictionary<string, TrainingVolumeDto> ByComp, List<int> Rpe)>();
            var weeks = new Dictionary<DateTime, (TrainingWeekDto Week, Dictionary<string, TrainingVolumeDto> ByComp)>();
            var rpes = new List<int>();
            var an = result.Analysis;
            double load = 0;
            var plannedRpes = new List<int>();
            var satisfaction = new List<int>();
            var rpeWeeks = new Dictionary<DateTime, (List<int> Planned, List<int> Reported, List<int> Start, List<int> End)>();

            foreach (var s in sessions)
            {
                var date = s.MicroStart.Date.AddDays(DayOffset(s.DayOfWeek));
                if (date < start || date > end) continue;
                var status = Norm(s.Status);
                if (status == "cancelada") continue;
                var done = status is "terminada" or "finalizada";

                result.Sessions++;
                if (done) result.SessionsDone++;
                if (done && s.AthleteRpe is { } rpe) rpes.Add(rpe);

                if (!rows.TryGetValue(s.AthleteId, out var row))
                {
                    people.TryGetValue(s.AthleteId, out var person);
                    row = (new TrainingAthleteRowDto
                    {
                        AthleteId = s.AthleteId,
                        Name = person?.Name ?? "Atleta",
                        Image = person?.Image,
                    }, new(), new());
                    rows[s.AthleteId] = row;
                }
                row.Row.Sessions++;
                if (done)
                {
                    row.Row.SessionsDone++;
                    if (s.AthleteRpe is { } r2) row.Rpe.Add(r2);
                }

                var monday = date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
                if (!weeks.TryGetValue(monday, out var week))
                {
                    week = (new TrainingWeekDto { WeekStart = monday }, new());
                    weeks[monday] = week;
                }

                // ── Análisis del montaje y del momento de la sesión ──
                if (done)
                {
                    var minutes = s.StartTime.HasValue && s.EndTime.HasValue && s.EndTime > s.StartTime
                        ? Math.Max(0, (s.EndTime.Value - s.StartTime.Value).TotalMinutes - s.PausedSeconds / 60.0)
                        : s.Duration;
                    an.Minutes += minutes;
                    if (s.AthleteRpe is { } lr) load += lr * minutes;
                    if (s.PlannedRpe is { } pr) plannedRpes.Add(pr);
                    if (s.AthleteSatisfaction is { } sat) satisfaction.Add(sat);
                    if (!rpeWeeks.TryGetValue(monday, out var rw)) rpeWeeks[monday] = rw = (new List<int>(), new List<int>(), new List<int>(), new List<int>());
                    if (s.PlannedRpe is { } a1) rw.Planned.Add(a1);
                    if (s.AthleteRpe is { } a2) rw.Reported.Add(a2);
                    if (s.StartFatigueRpe is { } a3) rw.Start.Add(a3);
                    if (s.EndFatigueRpe is { } a4) rw.End.Add(a4);
                    Group(an.ByWeekday, WeekdayKeys[((int)date.DayOfWeek + 6) % 7], WeekdayNames[((int)date.DayOfWeek + 6) % 7])
                        .Sessions++;
                }
                var ordered = s.Parts.SelectMany(pp => pp.Sections).Where(x => x.NumberOfThrows > 0).ToList();
                if (ordered.Count > 0 && ordered.All(x => x.EndTime != null))
                    ordered = ordered.OrderBy(x => x.EndTime).ToList();
                for (var i = 0; i < ordered.Count; i++)
                {
                    var x = ordered[i];
                    var xDone = Norm(x.Status) == "terminada" || x.Hits != null;
                    void Add(List<TrainingGroupDto> list, string key, string label) =>
                        Group(list, key, label).Add(x.NumberOfThrows, xDone, x.Hits);

                    var moment = Math.Min(2, i * 3 / ordered.Count);
                    Add(an.BySessionMoment, MomentKeys[moment], MomentNames[moment]);

                    var range = RangeOf(x.Distance, x.Meters);
                    if (range != null) Add(an.ByRange, range, RangeNames[range]);
                    if (x.Meters is > 0 and <= 13 && x.Meters is { } m)
                    {
                        var bin = Math.Round(m * 2, MidpointRounding.AwayFromZero) / 2;
                        Add(an.ByMeters, bin.ToString("0.0", CultureInfo.InvariantCulture), bin.ToString("0.#", Es) + " m");
                    }
                    if (x.Box is >= 1 and <= 6) Add(an.ByBox, $"{x.Box}", $"Cajón {x.Box}");
                    if (x.RightHandPercent is { } rh)
                    {
                        var hand = rh >= 80 ? "derecha" : rh <= 20 ? "izquierda" : "mixta";
                        Add(an.ByHand, hand, Cap(hand));
                    }
                    var color = Norm(x.BallColor);
                    if (color is "roja" or "azul") Add(an.ByColor, color, Cap(color));
                    var modality = Norm(x.Modality);
                    if (modality is "individual" or "pares" or "equipos") Add(an.ByModality, modality, Cap(modality));
                    Add(an.ByDiagonal, x.IsOwnDiagonal ? "propia" : "contraria", x.IsOwnDiagonal ? "Propia" : "Contraria");
                    if (xDone)
                        Add(an.ByWeekday, WeekdayKeys[((int)date.DayOfWeek + 6) % 7], WeekdayNames[((int)date.DayOfWeek + 6) % 7]);

                    if (xDone && x.Hits is { } h && Norm(x.GoalMode) == "aciertos" && x.TargetHits is > 0)
                    {
                        if (h >= x.TargetHits) an.GoalsReached++;
                        else if (x.MinHits is > 0 && h >= x.MinHits) an.GoalsMinimum++;
                        else an.GoalsMissed++;
                    }
                    if (xDone && x.Hits is { } ah && x.CoachHits is { } ch)
                    {
                        an.ValidatedSets++;
                        an.ValidatedThrows += x.NumberOfThrows;
                        an.ValidatedAthleteHits += Math.Min(ah, x.NumberOfThrows);
                        an.ValidatedCoachHits += Math.Min(ch, x.NumberOfThrows);
                    }
                }

                foreach (var part in s.Parts)
                {
                    var key = ComponentKey(part.Name, names);
                    if (!components.TryGetValue(key, out var comp))
                    {
                        comp = new TrainingComponentDto
                        {
                            Key = key,
                            Name = key == Other ? "Otros ejercicios" : names.Component(key),
                        };
                        components[key] = comp;
                    }
                    foreach (var sec in part.Sections)
                    {
                        if (sec.NumberOfThrows <= 0) continue;
                        // Tanda hecha: marcada como terminada o con aciertos registrados.
                        var secDone = Norm(sec.Status) == "terminada" || sec.Hits != null;
                        var (code, label) = Exercise(sec.Name);
                        label = key == Other ? label : names.Section(key, code, label);

                        result.Total.Add(sec.NumberOfThrows, secDone, sec.Hits);
                        comp.Add(sec.NumberOfThrows, secDone, sec.Hits);
                        row.Row.Add(sec.NumberOfThrows, secDone, sec.Hits);
                        week.Week.Add(sec.NumberOfThrows, secDone, sec.Hits);

                        if (!exercises.TryGetValue((key, code), out var ex))
                        {
                            ex = new TrainingExerciseDto { Code = code, Name = label };
                            exercises[(key, code)] = ex;
                            comp.Exercises.Add(ex);
                        }
                        ex.Add(sec.NumberOfThrows, secDone, sec.Hits);

                        (row.ByComp.TryGetValue(key, out var rc) ? rc : row.ByComp[key] = new TrainingVolumeDto())
                            .Add(sec.NumberOfThrows, secDone, sec.Hits);
                        (week.ByComp.TryGetValue(key, out var wc) ? wc : week.ByComp[key] = new TrainingVolumeDto())
                            .Add(sec.NumberOfThrows, secDone, sec.Hits);
                    }
                }
            }

            // Orden fijo de componentes (como el microciclo) y "otros" al final.
            var order = MicroTemplateCatalog.ComponentKeys.ToList();
            result.Components = components.Values
                .OrderBy(c => order.IndexOf(c.Key) is var i && i >= 0 ? i : 99)
                .ToList();
            foreach (var c in result.Components)
                c.Exercises = c.Exercises.OrderByDescending(e => e.Planned).ToList();

            result.AthleteRows = rows.Values.Select(r =>
            {
                r.Row.AvgRpe = r.Rpe.Count > 0 ? Math.Round(r.Rpe.Average(), 1) : null;
                r.Row.EffectivenessByComponent = r.ByComp.ToDictionary(k => k.Key, v => v.Value.Effectiveness);
                r.Row.DoneByComponent = r.ByComp.ToDictionary(k => k.Key, v => v.Value.Done);
                return r.Row;
            })
            .OrderByDescending(r => r.Effectiveness ?? -1).ThenBy(r => r.Name)
            .ToList();

            result.Weeks = weeks.Values.OrderBy(w => w.Week.WeekStart).Select(w =>
            {
                w.Week.EffectivenessByComponent = w.ByComp.ToDictionary(k => k.Key, v => v.Value.Effectiveness);
                return w.Week;
            }).ToList();

            result.Athletes = rows.Count;
            result.AvgRpe = rpes.Count > 0 ? Math.Round(rpes.Average(), 1) : null;

            an.Minutes = Math.Round(an.Minutes);
            var weeksInPeriod = Math.Max(1.0, ((end - start).TotalDays + 1) / 7.0);
            an.WeeklyLoad = load > 0 && rows.Count > 0 ? Math.Round(load / rows.Count / weeksInPeriod) : null;
            an.AvgPlannedRpe = plannedRpes.Count > 0 ? Math.Round(plannedRpes.Average(), 1) : null;
            an.AvgSatisfaction = satisfaction.Count > 0 ? Math.Round(satisfaction.Average(), 1) : null;
            an.ByRange = an.ByRange.OrderBy(g => Array.IndexOf(RangeKeys, g.Key)).ToList();
            an.ByMeters = an.ByMeters.OrderBy(g => double.Parse(g.Key, CultureInfo.InvariantCulture)).ToList();
            an.ByBox = an.ByBox.OrderBy(g => g.Key).ToList();
            an.ByHand = an.ByHand.OrderBy(g => Array.IndexOf(new[] { "derecha", "izquierda", "mixta" }, g.Key)).ToList();
            an.ByModality = an.ByModality.OrderBy(g => Array.IndexOf(new[] { "individual", "pares", "equipos" }, g.Key)).ToList();
            an.ByDiagonal = an.ByDiagonal.OrderBy(g => g.Key == "propia" ? 0 : 1).ToList();
            an.BySessionMoment = an.BySessionMoment.OrderBy(g => Array.IndexOf(MomentKeys, g.Key)).ToList();
            an.ByWeekday = an.ByWeekday.OrderBy(g => Array.IndexOf(WeekdayKeys, g.Key)).ToList();
            static double? Avg(List<int> l) => l.Count > 0 ? Math.Round(l.Average(), 1) : null;
            an.RpeWeeks = rpeWeeks.OrderBy(w => w.Key).Select(w => new TrainingRpeWeekDto
            {
                WeekStart = w.Key,
                PlannedRpe = Avg(w.Value.Planned),
                ReportedRpe = Avg(w.Value.Reported),
                StartFatigue = Avg(w.Value.Start),
                EndFatigue = Avg(w.Value.End),
            }).ToList();
            return ResponseContract<TrainingIndicatorsDto>.Ok(result);
        }

        /// <summary>ES: Componente de una parte de la sesión por su nombre (vigente, original o palabra clave).</summary>
        internal static string ComponentKey(string? partName, TechnicalNames names)
        {
            var n = Normalize(partName);
            if (n.Length == 0) return Other;
            foreach (var key in MicroTemplateCatalog.ComponentKeys)
            {
                if (n == Normalize(names.Component(key)) || n == Normalize(MicroTemplateCatalog.ComponentNames[key]) || n == key)
                    return key;
            }
            if (n.Contains("propul")) return MicroTemplateCatalog.Propulsion;
            if (n.Contains("saremas")) return MicroTemplateCatalog.Saremas;
            if (n.Replace(" ", "").Contains("2x1")) return MicroTemplateCatalog.TwoByOne;
            if (n.Contains("escenario") || n.Contains("juego")) return MicroTemplateCatalog.Scenarios;
            return Other;
        }

        /// <summary>ES: "Ap · Aproximación" → ("Ap", "Aproximación"); sin código → (nombre, nombre).</summary>
        internal static (string Code, string Name) Exercise(string? sectionName)
        {
            var s = (sectionName ?? "").Trim();
            var i = s.IndexOf(" · ", StringComparison.Ordinal);
            if (i > 0) return (s[..i].Trim(), s[(i + 3)..].Trim());
            return (s.Length == 0 ? "—" : s, s.Length == 0 ? "Sin nombre" : s);
        }

        private static string Norm(string? s) => (s ?? "").Trim().ToLowerInvariant();

        private static readonly CultureInfo Es = new("es-CO");
        internal static readonly string[] RangeKeys = { "corta", "media", "larga" };
        private static readonly Dictionary<string, string> RangeNames = new()
        {
            ["corta"] = "Corta", ["media"] = "Media", ["larga"] = "Larga",
        };
        private static readonly string[] MomentKeys = { "inicio", "mitad", "final" };
        private static readonly string[] MomentNames = { "Inicio", "Mitad", "Final" };
        private static readonly string[] WeekdayKeys = { "lun", "mar", "mie", "jue", "vie", "sab", "dom" };
        private static readonly string[] WeekdayNames = { "Lun", "Mar", "Mié", "Jue", "Vie", "Sáb", "Dom" };

        private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

        /// <summary>ES: Grupo del análisis con esa clave (lo crea si no existe).</summary>
        private static TrainingGroupDto Group(List<TrainingGroupDto> list, string key, string label)
        {
            var g = list.FirstOrDefault(x => x.Key == key);
            if (g == null)
            {
                g = new TrainingGroupDto { Key = key, Label = label };
                list.Add(g);
            }
            return g;
        }

        /// <summary>ES: Rango de distancia: el marcado en el montaje o, si no, por metros (corta ≤ 4, media ≤ 7).</summary>
        public static string? RangeOf(string? distance, double? meters)
        {
            var d = Norm(distance);
            if (d is "corta" or "media" or "larga") return d;
            if (meters is not > 0) return null;
            return meters <= 4 ? "corta" : meters <= 7 ? "media" : "larga";
        }

        private static string Normalize(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return string.Empty;
            var d = s.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (var ch in d)
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(ch);
            return sb.ToString().Replace("+", "").Trim();
        }

        private static int DayOffset(string? day) => Norm(day) switch
        {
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

namespace BocciaCoaching.Controllers.V1
{
    using BocciaCoaching.Models.DTO.Statistic;
    using BocciaCoaching.Services.Statistics;

    /// <summary>
    /// ES: Indicadores de entrenamiento por componente técnico. Con <c>teamId</c> el entrenador ve
    /// todo el equipo o filtra por <c>athleteId</c>; sin equipo, el atleta ve los suyos.
    /// </summary>
    [Route("api/v1/statistics/training")]
    [Tags("Estadísticas")]
    [Authorize]
    public sealed class TrainingIndicatorsController(ITrainingIndicatorsService service) : ApiControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<ResponseContract<TrainingIndicatorsDto>>> Get(
            [FromQuery] Guid? teamId, [FromQuery] Guid? athleteId,
            [FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
            => FromResult(await service.GetAsync(User.GetUserId(), User.IsInRole(AuthRoles.Admin), teamId, athleteId, from, to, ct));
    }
}
