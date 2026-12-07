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
                    !await db.Macrocycles.AnyAsync(m => m.AthleteId == aid && m.CoachId == requesterId, ct))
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
                    MicroStart = s.Microcycle!.StartDate,
                    AthleteId = s.Microcycle.Macrocycle!.AthleteId,
                    Parts = s.Parts.Where(p => p.QuizId == null).Select(p => new
                    {
                        p.Name,
                        Sections = p.Sections.Select(x => new { x.Name, x.NumberOfThrows, x.Status, x.Hits }).ToList(),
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
