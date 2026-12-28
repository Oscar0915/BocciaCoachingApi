using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Planning;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;
using static BocciaCoaching.Services.Planning.MicroTemplateCatalog;

namespace BocciaCoaching.Services.Planning
{
    public interface IEffectivenessService
    {
        Task<ResponseContract<AthleteEffectivenessDto>> ForAthleteAsync(Guid userId, bool isAdmin, Guid athleteId, CancellationToken ct = default);

        /// <summary>ES: Efectividad del atleta dueño de la sesión a la que pertenece la parte.</summary>
        Task<ResponseContract<AthleteEffectivenessDto>> ForSessionPartAsync(Guid userId, bool isAdmin, Guid sessionPartId, CancellationToken ct = default);

        /// <summary>ES: Rendimiento por distancia (últimas evaluaciones de fuerza y dirección).</summary>
        Task<ResponseContract<DistanceProfileDto>> DistanceProfileAsync(Guid userId, bool isAdmin, Guid athleteId, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Efectividad actual del atleta en cada ejercicio del catálogo técnico, a partir de sus
    /// últimas evaluaciones: control de fuerza, control de dirección y SAREMAS+.
    /// </summary>
    public sealed class EffectivenessService(ApplicationDbContext context, ILogger<EffectivenessService> logger) : IEffectivenessService
    {
        private const double SaremasMax = 5.0;

        // ── Gestos de SAREMAS+ que mide cada ejercicio ───────────────────
        // Nombres tal como se registran en la evaluación SAREMAS+ (app: kSaremasComponentPerThrow).

        private static readonly Dictionary<string, string[]> SaremasByCode = new(StringComparer.OrdinalIgnoreCase)
        {
            ["S"] = new[] { "Salida" },
            ["Ap"] = new[] { "Arrimar", "Arrima R Zona" },
            ["Rb"] = new[] { "Romper" },
            ["Ra"] = new[] { "Romper AE" },
            ["Rr"] = new[] { "Romper" },
            ["Ez"] = new[] { "Empujar A" },
            ["Ef"] = new[] { "Empujar F" },
            ["El"] = new[] { "Empujar LA" },
            ["M"] = new[] { "Montar" },
            ["At"] = new[] { "Apoyar" },
            ["Sa"] = new[] { "Sapito AE" },
            ["Sb"] = new[] { "Sapito Ras" },
            ["+"] = new[] { "Penal" },
            ["Lib"] = new[] { "Libre Entrega" },
        };

        /// <summary>ES: Gestos de cada lanzamiento de un 2x1 (p. ej. "R-A" = romper y arrimar).</summary>
        private static readonly Dictionary<string, string[]> TwoByOneTokens = new(StringComparer.OrdinalIgnoreCase)
        {
            ["R"] = new[] { "Romper" },
            ["D"] = new[] { "Romper" },
            ["A"] = new[] { "Arrimar", "Arrima R Zona" },
            ["Ap"] = new[] { "Arrimar", "Arrima R Zona" },
            ["M"] = new[] { "Montar" },
            ["Ez"] = new[] { "Empujar A" },
            ["S"] = new[] { "Sapito Ras", "Sapito AE" },
            ["Ra"] = new[] { "Romper AE" },
        };

        /// <summary>ES: Evaluaciones de cada tipo que se tienen en cuenta (las más recientes).</summary>
        private const int ProfileEvaluations = 3;

        public async Task<ResponseContract<DistanceProfileDto>> DistanceProfileAsync(
            Guid userId, bool isAdmin, Guid athleteId, CancellationToken ct = default)
        {
            try
            {
                if (userId != athleteId && !isAdmin && !await CanManageAthleteAsync(userId, athleteId, ct))
                    return ResponseContract<DistanceProfileDto>.Forbidden("No tienes acceso a este atleta.");

                var strengthIds = await context.StrengthStatistics.AsNoTracking()
                    .Where(s => s.AthleteId == athleteId && s.AssessStrength != null)
                    .OrderByDescending(s => s.AssessStrength!.EvaluationDate)
                    .Select(s => new { s.AssessStrengthId, s.AssessStrength!.EvaluationDate })
                    .Take(ProfileEvaluations)
                    .ToListAsync(ct);
                var directionIds = await context.DirectionStatistics.AsNoTracking()
                    .Where(s => s.AthleteId == athleteId && s.AssessDirection != null)
                    .OrderByDescending(s => s.AssessDirection!.EvaluationDate)
                    .Select(s => new { s.AssessDirectionId, s.AssessDirection!.EvaluationDate })
                    .Take(ProfileEvaluations)
                    .ToListAsync(ct);

                var sIds = strengthIds.Select(x => x.AssessStrengthId).ToList();
                var dIds = directionIds.Select(x => x.AssessDirectionId).ToList();
                var throws = new List<(decimal? Distance, decimal? Score)>();
                if (sIds.Count > 0)
                    throws.AddRange((await context.EvaluationDetailStrengths.AsNoTracking()
                            .Where(d => d.AthleteId == athleteId && d.Status && sIds.Contains(d.AssessStrengthId))
                            .Select(d => new { d.TargetDistance, d.ScoreObtained })
                            .ToListAsync(ct))
                        .Select(d => (d.TargetDistance, d.ScoreObtained)));
                if (dIds.Count > 0)
                    throws.AddRange((await context.EvaluationDetailDirections.AsNoTracking()
                            .Where(d => d.AthleteId == athleteId && d.Status && dIds.Contains(d.AssessDirectionId))
                            .Select(d => new { d.TargetDistance, d.ScoreObtained })
                            .ToListAsync(ct))
                        .Select(d => (d.TargetDistance, d.ScoreObtained)));

                var dto = BuildDistanceProfile(throws);
                dto.AthleteId = athleteId;
                dto.Evaluations = strengthIds.Count + directionIds.Count;
                dto.LastDate = strengthIds.Select(x => (DateTime?)x.EvaluationDate)
                    .Concat(directionIds.Select(x => (DateTime?)x.EvaluationDate))
                    .Max();
                return ResponseContract<DistanceProfileDto>.Ok(dto, "Rendimiento por distancia");
            }
            catch (Exception e)
            {
                logger.LogError(e, "Error al calcular el rendimiento por distancia del atleta {Athlete}", athleteId);
                return ResponseContract<DistanceProfileDto>.Fail("No se pudo calcular el rendimiento por distancia.");
            }
        }

        /// <summary>
        /// ES: Agrupa los lanzamientos por distancia (redondeada a 0,5 m) y marca las 3 más débiles
        /// (con al menos 2 lanzamientos), de la peor a la mejor.
        /// </summary>
        public static DistanceProfileDto BuildDistanceProfile(IEnumerable<(decimal? Distance, decimal? Score)> throws)
        {
            var points = throws
                .Where(t => t.Distance is > 0 && t.Score != null)
                .GroupBy(t => Math.Round((double)t.Distance!.Value * 2, MidpointRounding.AwayFromZero) / 2)
                .Select(g => new DistancePointDto
                {
                    Meters = g.Key,
                    Throws = g.Count(),
                    Percent = StrengthStatsCalculator.Percent(g.Sum(t => (double)t.Score!.Value),
                        g.Count() * StrengthStatsCalculator.MaxScorePerThrow),
                    HitPercent = StrengthStatsCalculator.Percent(
                        g.Count(t => t.Score >= StrengthStatsCalculator.EffectiveScore), g.Count()),
                })
                .OrderBy(p => p.Meters)
                .ToList();
            return new DistanceProfileDto
            {
                Points = points,
                Weakest = points.Where(p => p.Throws >= 2)
                    .OrderBy(p => p.Percent).ThenByDescending(p => p.Meters)
                    .Take(3)
                    .Select(p => p.Meters)
                    .ToList(),
            };
        }

        public async Task<ResponseContract<AthleteEffectivenessDto>> ForSessionPartAsync(
            Guid userId, bool isAdmin, Guid sessionPartId, CancellationToken ct = default)
        {
            var athleteId = await context.SessionParts.AsNoTracking()
                .Where(p => p.SessionPartId == sessionPartId)
                .Select(p => (Guid?)p.TrainingSession!.Microcycle!.Macrocycle!.AthleteId)
                .FirstOrDefaultAsync(ct);
            if (athleteId is null)
                return ResponseContract<AthleteEffectivenessDto>.NotFound("La parte de la sesión no existe.");
            return await ForAthleteAsync(userId, isAdmin, athleteId.Value, ct);
        }

        public async Task<ResponseContract<AthleteEffectivenessDto>> ForAthleteAsync(
            Guid userId, bool isAdmin, Guid athleteId, CancellationToken ct = default)
        {
            try
            {
                if (userId != athleteId && !isAdmin && !await CanManageAthleteAsync(userId, athleteId, ct))
                    return ResponseContract<AthleteEffectivenessDto>.Forbidden("No tienes acceso a este atleta.");

                var user = await context.Users.AsNoTracking()
                    .Where(u => u.UserId == athleteId)
                    .Select(u => new { u.FirstName, u.LastName })
                    .FirstOrDefaultAsync(ct);
                if (user == null)
                    return ResponseContract<AthleteEffectivenessDto>.NotFound("Atleta no encontrado.");

                // Control de fuerza: las dos últimas evaluaciones (la actual y la anterior).
                var strength = await context.StrengthStatistics.AsNoTracking()
                    .Where(s => s.AthleteId == athleteId && s.AssessStrength != null)
                    .OrderByDescending(s => s.AssessStrength!.EvaluationDate)
                    .Take(2)
                    .Select(s => new AreaRow(s.AssessStrength!.EvaluationDate, s.EffectivenessPercentage,
                        s.ShortEffectivenessPercentage, s.MediumEffectivenessPercentage, s.LongEffectivenessPercentage))
                    .ToListAsync(ct);
                var strengthCount = await context.StrengthStatistics
                    .CountAsync(s => s.AthleteId == athleteId && s.AssessStrength != null, ct);

                var direction = await context.DirectionStatistics.AsNoTracking()
                    .Where(s => s.AthleteId == athleteId && s.AssessDirection != null)
                    .OrderByDescending(s => s.AssessDirection!.EvaluationDate)
                    .Take(2)
                    .Select(s => new AreaRow(s.AssessDirection!.EvaluationDate, s.EffectivenessPercentage,
                        s.ShortEffectivenessPercentage, s.MediumEffectivenessPercentage, s.LongEffectivenessPercentage))
                    .ToListAsync(ct);
                var directionCount = await context.DirectionStatistics
                    .CountAsync(s => s.AthleteId == athleteId && s.AssessDirection != null, ct);

                // SAREMAS+: puntaje por evaluación terminada; los gestos se toman de la última.
                var saremasEvals = await context.SaremasThrows.AsNoTracking()
                    .Where(t => t.AthleteId == athleteId && t.Status
                                && t.SaremasEvaluation != null && t.SaremasEvaluation.State == "Completed")
                    .GroupBy(t => new { t.SaremasEvalId, t.SaremasEvaluation!.EvaluationDate })
                    .Select(g => new { g.Key.SaremasEvalId, g.Key.EvaluationDate, Average = g.Average(t => t.ScoreValue ?? t.ScoreObtained) })
                    .OrderByDescending(g => g.EvaluationDate)
                    .ToListAsync(ct);

                var gestures = new Dictionary<string, EffectivenessItemDto>(StringComparer.OrdinalIgnoreCase);
                if (saremasEvals.Count > 0)
                {
                    var lastId = saremasEvals[0].SaremasEvalId;
                    var rows = await context.SaremasThrows.AsNoTracking()
                        .Where(t => t.SaremasEvalId == lastId && t.AthleteId == athleteId && t.Status)
                        .GroupBy(t => t.TechnicalComponent)
                        .Select(g => new { Name = g.Key, Average = g.Average(t => t.ScoreValue ?? t.ScoreObtained), Throws = g.Count() })
                        .ToListAsync(ct);
                    foreach (var r in rows.Where(r => !string.IsNullOrWhiteSpace(r.Name)))
                        gestures[r.Name.Trim()] = new EffectivenessItemDto
                        {
                            Name = r.Name.Trim(),
                            Percent = Pct(r.Average),
                            Throws = r.Throws,
                        };
                }

                var dto = new AthleteEffectivenessDto
                {
                    AthleteId = athleteId,
                    AthleteName = $"{user.FirstName} {user.LastName}".Trim(),
                    Strength = Area("Control de fuerza", strength, strengthCount),
                    Direction = Area("Control de dirección", direction, directionCount),
                    Saremas = saremasEvals.Count == 0 ? null : new EffectivenessAreaDto
                    {
                        Name = "SAREMAS+",
                        Percent = Pct(saremasEvals[0].Average),
                        Change = saremasEvals.Count > 1 ? Math.Round(Pct(saremasEvals[0].Average) - Pct(saremasEvals[1].Average), 1) : null,
                        LastDate = saremasEvals[0].EvaluationDate,
                        Evaluations = saremasEvals.Count,
                    },
                };
                dto.Codes = BuildCodes(dto, gestures);
                return ResponseContract<AthleteEffectivenessDto>.Ok(dto, "Efectividad del atleta");
            }
            catch (Exception e)
            {
                logger.LogError(e, "Error al calcular la efectividad del atleta {AthleteId}", athleteId);
                return ResponseContract<AthleteEffectivenessDto>.Fail("No se pudo calcular la efectividad del atleta.");
            }
        }

        // ══════════════════════════════════════════════════════════════
        // EJERCICIOS DEL CATÁLOGO
        // ══════════════════════════════════════════════════════════════

        private static List<CodeEffectivenessDto> BuildCodes(
            AthleteEffectivenessDto dto, IReadOnlyDictionary<string, EffectivenessItemDto> gestures)
        {
            var list = new List<CodeEffectivenessDto>();
            foreach (var component in Default("ordinario").Components)
            {
                foreach (var section in component.Sections)
                {
                    var item = new CodeEffectivenessDto
                    {
                        ComponentKey = component.Key,
                        Code = section.Code,
                        Name = section.Name,
                    };
                    switch (component.Key)
                    {
                        case Propulsion:
                            FillPropulsion(item, dto);
                            break;
                        case Saremas:
                            FillGestures(item, dto, gestures,
                                SaremasByCode.GetValueOrDefault(section.Code) ?? Array.Empty<string>());
                            break;
                        case TwoByOne:
                            var names = section.Code.Split('-', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                                .SelectMany(t => TwoByOneTokens.GetValueOrDefault(t) ?? Array.Empty<string>())
                                .Distinct(StringComparer.OrdinalIgnoreCase)
                                .ToArray();
                            FillGestures(item, dto, gestures, names);
                            break;
                        default:
                            FillOverall(item, dto.Saremas, "Promedio general de SAREMAS+ (situaciones de juego)");
                            break;
                    }
                    list.Add(item);
                }
            }
            return list;
        }

        private static void FillPropulsion(CodeEffectivenessDto item, AthleteEffectivenessDto dto)
        {
            switch (item.Code.ToUpperInvariant())
            {
                case "FUE":
                    FillArea(item, dto.Strength, "Evaluación de control de fuerza");
                    break;
                case "DIR":
                    FillArea(item, dto.Direction, "Evaluación de control de dirección");
                    break;
                default:
                    // Cadencia y trayectoria no tienen prueba propia: se usa el promedio de fuerza y dirección.
                    var areas = new[] { dto.Strength, dto.Direction }.Where(a => a != null).Select(a => a!).ToList();
                    item.Source = "Promedio de control de fuerza y de dirección";
                    item.Note = "No hay una evaluación específica para este ejercicio.";
                    if (areas.Count == 0) return;
                    item.Percent = Math.Round(areas.Average(a => a.Percent), 1);
                    item.Short = Avg(areas.Select(a => a.Short));
                    item.Medium = Avg(areas.Select(a => a.Medium));
                    item.Long = Avg(areas.Select(a => a.Long));
                    item.LastDate = areas.Max(a => a.LastDate);
                    item.Items = areas.Select(a => new EffectivenessItemDto { Name = a.Name, Percent = a.Percent }).ToList();
                    break;
            }
        }

        private static void FillArea(CodeEffectivenessDto item, EffectivenessAreaDto? area, string source)
        {
            item.Source = source;
            if (area == null) return;
            item.Percent = area.Percent;
            item.Change = area.Change;
            item.Short = area.Short;
            item.Medium = area.Medium;
            item.Long = area.Long;
            item.LastDate = area.LastDate;
        }

        private static void FillGestures(
            CodeEffectivenessDto item, AthleteEffectivenessDto dto,
            IReadOnlyDictionary<string, EffectivenessItemDto> gestures, string[] names)
        {
            var found = names.Where(gestures.ContainsKey).Select(n => gestures[n]).ToList();
            if (found.Count == 0)
            {
                FillOverall(item, dto.Saremas, "Promedio general de SAREMAS+");
                if (names.Length > 0)
                    item.Note = $"La última evaluación SAREMAS+ no tiene lanzamientos de {string.Join(" / ", names)}.";
                return;
            }
            var throws = found.Sum(f => f.Throws);
            item.Percent = Math.Round(found.Sum(f => f.Percent * f.Throws) / Math.Max(1, throws), 1);
            item.Items = found;
            item.Source = "Última evaluación SAREMAS+";
            item.LastDate = dto.Saremas?.LastDate;
        }

        private static void FillOverall(CodeEffectivenessDto item, EffectivenessAreaDto? saremas, string source)
        {
            item.Source = source;
            if (saremas == null) return;
            item.Percent = saremas.Percent;
            item.Change = saremas.Change;
            item.LastDate = saremas.LastDate;
        }

        // ══════════════════════════════════════════════════════════════
        // UTILIDADES
        // ══════════════════════════════════════════════════════════════

        private sealed record AreaRow(DateTime Date, double Percent, double Short, double Medium, double Long);

        private static EffectivenessAreaDto? Area(string name, List<AreaRow> rows, int count) => rows.Count == 0 ? null : new()
        {
            Name = name,
            Percent = Math.Round(rows[0].Percent, 1),
            Change = rows.Count > 1 ? Math.Round(rows[0].Percent - rows[1].Percent, 1) : null,
            Short = Math.Round(rows[0].Short, 1),
            Medium = Math.Round(rows[0].Medium, 1),
            Long = Math.Round(rows[0].Long, 1),
            LastDate = rows[0].Date,
            Evaluations = count,
        };

        private static double Pct(double average) => Math.Round(average / SaremasMax * 100, 1);

        private static double? Avg(IEnumerable<double?> values)
        {
            var list = values.Where(v => v.HasValue).Select(v => v!.Value).ToList();
            return list.Count == 0 ? null : Math.Round(list.Average(), 1);
        }

        private Task<bool> IsCoachOfTeamAsync(Guid userId, Guid teamId, CancellationToken ct) =>
            context.Teams.AnyAsync(t => t.TeamId == teamId &&
                (t.CoachId == userId ||
                 context.TeamsUsers.Any(c => c.TeamId == teamId && c.UserId == userId && c.Status &&
                                             c.User!.UserRoles!.Any(ur => ur.RolId == RoleIds.Coach))), ct);

        /// <summary>ES: Entrenador de algún equipo del atleta o de alguno de sus macrociclos.</summary>
        private async Task<bool> CanManageAthleteAsync(Guid userId, Guid athleteId, CancellationToken ct)
        {
            if (await context.Macrocycles.AnyAsync(m => m.AthleteId == athleteId && m.CoachId == userId &&
                    context.TeamsUsers.Any(tu => tu.TeamId == m.TeamId && tu.UserId == athleteId), ct))
                return true;
            var teamIds = await context.TeamsUsers.AsNoTracking()
                .Where(tu => tu.UserId == athleteId && tu.Status)
                .Select(tu => tu.TeamId)
                .ToListAsync(ct);
            foreach (var teamId in teamIds)
                if (await IsCoachOfTeamAsync(userId, teamId, ct))
                    return true;
            return false;
        }
    }
}
