using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Statistic;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Statistics
{
    public interface IHandStatsService
    {
        /// <summary>
        /// ES: Resultados por mano de una evaluación (fuerza, dirección o SAREMAS+). El entrenador
        /// ve a todos los atletas; un atleta solo se ve a sí mismo.
        /// </summary>
        Task<ResponseContract<EvaluationHandsDto>> GetAsync(
            string type, Guid evaluationId, Guid userId, bool isAdmin, CancellationToken ct = default);

        /// <summary>ES: Resultados por mano de varias evaluaciones de un atleta (clave = id de la evaluación).</summary>
        Task<Dictionary<Guid, List<HandResultDto>>> ForAthleteAsync(
            string type, IReadOnlyCollection<Guid> evaluationIds, Guid athleteId, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Compara el rendimiento con la mano derecha y la izquierda. Con la evaluación simultánea
    /// (ambas manos) el atleta lanza dos veces en cada zona, una con cada mano, y aquí se separan.
    /// </summary>
    public sealed class HandStatsService(ApplicationDbContext context, ILogger<HandStatsService> logger) : IHandStatsService
    {
        public const string Strength = "fuerza";
        public const string Direction = "direccion";
        public const string Saremas = "saremas";

        private sealed record Row(Guid EvaluationId, Guid AthleteId, int Order, string? Hand, decimal? Distance, decimal? Score);

        public async Task<ResponseContract<EvaluationHandsDto>> GetAsync(
            string type, Guid evaluationId, Guid userId, bool isAdmin, CancellationToken ct = default)
        {
            try
            {
                var kind = NormalizeType(type);
                if (kind == null)
                    return ResponseContract<EvaluationHandsDto>.Invalid("El tipo debe ser fuerza, direccion o saremas.");

                var header = await HeaderAsync(kind, evaluationId, ct);
                if (header == null)
                    return ResponseContract<EvaluationHandsDto>.NotFound("La evaluación no existe.");

                var canSeeAll = isAdmin || header.CoachId == userId || await IsCoachOfTeamAsync(userId, header.TeamId, ct);
                var rows = await RowsAsync(kind, new[] { evaluationId }, canSeeAll ? null : userId, ct);
                if (!canSeeAll && rows.Count == 0)
                    return ResponseContract<EvaluationHandsDto>.Forbidden("No tienes acceso a esta evaluación.");

                var athleteIds = rows.Select(r => r.AthleteId).Distinct().ToList();
                var names = await context.Users.AsNoTracking()
                    .Where(u => athleteIds.Contains(u.UserId))
                    .Select(u => new { u.UserId, Name = (u.FirstName ?? "") + " " + (u.LastName ?? "") })
                    .ToDictionaryAsync(u => u.UserId, u => u.Name.Trim(), ct);

                var dto = new EvaluationHandsDto
                {
                    EvaluationId = evaluationId,
                    Type = kind,
                    HandMode = header.HandMode,
                    Hand = header.Hand,
                    HandLabel = EvaluationHands.Label(header.HandMode, header.Hand),
                    Athletes = rows.GroupBy(r => r.AthleteId)
                        .Select(g => new AthleteHandsDto
                        {
                            AthleteId = g.Key,
                            AthleteName = names.GetValueOrDefault(g.Key, string.Empty),
                            Hands = Compute(kind, g),
                        })
                        .OrderBy(a => a.AthleteName)
                        .ToList(),
                };
                return ResponseContract<EvaluationHandsDto>.Ok(dto, "Resultados por mano");
            }
            catch (Exception e)
            {
                logger.LogError(e, "Error al calcular los resultados por mano de {Type} {Id}", type, evaluationId);
                return ResponseContract<EvaluationHandsDto>.Fail("No se pudieron calcular los resultados por mano.");
            }
        }

        public async Task<Dictionary<Guid, List<HandResultDto>>> ForAthleteAsync(
            string type, IReadOnlyCollection<Guid> evaluationIds, Guid athleteId, CancellationToken ct = default)
        {
            var kind = NormalizeType(type);
            if (kind == null || evaluationIds.Count == 0) return new();
            var rows = await RowsAsync(kind, evaluationIds, athleteId, ct);
            return rows.GroupBy(r => r.EvaluationId).ToDictionary(g => g.Key, g => Compute(kind, g));
        }

        // ══════════════════════════════════════════════════════════════
        // CÁLCULO
        // ══════════════════════════════════════════════════════════════

        private static List<HandResultDto> Compute(string kind, IEnumerable<Row> rows)
        {
            // Un lanzamiento por orden y mano (el último si se corrigió).
            var unique = rows.GroupBy(r => (r.Order, r.Hand)).Select(g => g.Last()).ToList();
            var byHand = unique
                .Where(r => r.Hand != null)
                .GroupBy(r => r.Hand!)
                .OrderBy(g => g.Key == EvaluationHands.Right ? 0 : 1);

            var result = new List<HandResultDto>();
            foreach (var g in byHand)
            {
                var list = g.ToList();
                var item = new HandResultDto { Hand = g.Key, Throws = list.Count };
                if (kind == Saremas)
                {
                    var avg = list.Count == 0 ? 0 : list.Average(r => (double)(r.Score ?? 0));
                    item.Effectiveness = Math.Round(avg / 5 * 100, 1);
                    item.Accuracy = StrengthStatsCalculator.Percent(list.Count(r => (r.Score ?? 0) >= StrengthStatsCalculator.EffectiveScore), list.Count);
                    item.AverageScore = Math.Round(avg, 2);
                }
                else
                {
                    var s = new StrengthStatistics();
                    StrengthStatsCalculator.Fill(s, list.Select(r => (r.Distance, r.Score)).ToList());
                    item.Effectiveness = s.EffectivenessPercentage;
                    item.Accuracy = s.AccuracyPercentage;
                    item.ShortEffectiveness = s.ShortEffectivenessPercentage;
                    item.MediumEffectiveness = s.MediumEffectivenessPercentage;
                    item.LongEffectiveness = s.LongEffectivenessPercentage;
                    item.AverageScore = list.Count == 0 ? 0 : Math.Round(list.Average(r => (double)(r.Score ?? 0)), 2);
                }
                result.Add(item);
            }
            return result;
        }

        // ══════════════════════════════════════════════════════════════
        // CONSULTAS
        // ══════════════════════════════════════════════════════════════

        private static string? NormalizeType(string? type) => (type ?? "").Trim().ToLowerInvariant() switch
        {
            "fuerza" or "strength" => Strength,
            "direccion" or "dirección" or "direction" => Direction,
            "saremas" or "saremas+" => Saremas,
            _ => null,
        };

        private sealed record Header(Guid CoachId, Guid TeamId, string? HandMode, string? Hand);

        private Task<Header?> HeaderAsync(string kind, Guid id, CancellationToken ct) => kind switch
        {
            Strength => context.AssessStrengths.AsNoTracking().Where(a => a.AssessStrengthId == id)
                .Select(a => new Header(a.CoachId, a.TeamId, a.HandMode, a.Hand)).FirstOrDefaultAsync(ct),
            Direction => context.AssessDirections.AsNoTracking().Where(a => a.AssessDirectionId == id)
                .Select(a => new Header(a.CoachId, a.TeamId, a.HandMode, a.Hand)).FirstOrDefaultAsync(ct),
            _ => context.SaremasEvaluations.AsNoTracking().Where(a => a.SaremasEvaluationId == id)
                .Select(a => new Header(a.CoachId, a.TeamId, a.HandMode, a.Hand)).FirstOrDefaultAsync(ct),
        };

        private async Task<List<Row>> RowsAsync(string kind, IReadOnlyCollection<Guid> ids, Guid? athleteId, CancellationToken ct)
        {
            switch (kind)
            {
                case Strength:
                {
                    var q = context.EvaluationDetailStrengths.AsNoTracking().Where(d => ids.Contains(d.AssessStrengthId));
                    if (athleteId != null) q = q.Where(d => d.AthleteId == athleteId);
                    var list = await q.OrderBy(d => d.CreatedAt)
                        .Select(d => new { d.AssessStrengthId, d.AthleteId, d.ThrowOrder, d.Hand, d.TargetDistance, d.ScoreObtained })
                        .ToListAsync(ct);
                    return list.Select(d => new Row(d.AssessStrengthId, d.AthleteId, d.ThrowOrder, d.Hand, d.TargetDistance, d.ScoreObtained)).ToList();
                }
                case Direction:
                {
                    var q = context.EvaluationDetailDirections.AsNoTracking().Where(d => ids.Contains(d.AssessDirectionId));
                    if (athleteId != null) q = q.Where(d => d.AthleteId == athleteId);
                    var list = await q.OrderBy(d => d.CreatedAt)
                        .Select(d => new { d.AssessDirectionId, d.AthleteId, d.ThrowOrder, d.Hand, d.TargetDistance, d.ScoreObtained })
                        .ToListAsync(ct);
                    return list.Select(d => new Row(d.AssessDirectionId, d.AthleteId, d.ThrowOrder, d.Hand, d.TargetDistance, d.ScoreObtained)).ToList();
                }
                default:
                {
                    var q = context.SaremasThrows.AsNoTracking().Where(t => ids.Contains(t.SaremasEvalId) && t.Status);
                    if (athleteId != null) q = q.Where(t => t.AthleteId == athleteId);
                    var list = await q.OrderBy(t => t.Timestamp)
                        .Select(t => new { t.SaremasEvalId, t.AthleteId, t.ThrowNumber, t.Hand, Score = t.ScoreValue ?? t.ScoreObtained })
                        .ToListAsync(ct);
                    return list.Select(t => new Row(t.SaremasEvalId, t.AthleteId, t.ThrowNumber, t.Hand, null, (decimal)t.Score)).ToList();
                }
            }
        }

        private Task<bool> IsCoachOfTeamAsync(Guid userId, Guid teamId, CancellationToken ct) =>
            context.Teams.AnyAsync(t => t.TeamId == teamId &&
                (t.CoachId == userId ||
                 context.TeamsUsers.Any(c => c.TeamId == teamId && c.UserId == userId && c.Status &&
                                             c.User!.UserRoles!.Any(ur => ur.RolId == RoleIds.Coach))), ct);
    }
}
