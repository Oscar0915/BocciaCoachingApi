using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Statistic;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Statistics
{
    public interface IMyEvaluationsService
    {
        Task<ResponseContract<MyEvaluationsDto>> GetAsync(Guid athleteId, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Resultados de las evaluaciones terminadas de un atleta (fuerza, dirección y SAREMAS+).
    /// Solo lectura y con proyecciones: no se cargan lanzamientos ni entidades completas.
    /// </summary>
    public sealed class MyEvaluationsService(
        ApplicationDbContext context,
        IHandStatsService handStats,
        ILogger<MyEvaluationsService> logger) : IMyEvaluationsService
    {
        private const int SaremasMaxPerThrow = 5;

        public async Task<ResponseContract<MyEvaluationsDto>> GetAsync(Guid athleteId, CancellationToken ct = default)
        {
            try
            {
                var user = await context.Users.AsNoTracking()
                    .Where(u => u.UserId == athleteId)
                    .Select(u => new { u.FirstName, u.LastName })
                    .FirstOrDefaultAsync(ct);
                if (user == null)
                    return ResponseContract<MyEvaluationsDto>.NotFound("Atleta no encontrado.");

                // Fuerza: una fila de estadísticas por evaluación terminada.
                var strength = await context.StrengthStatistics.AsNoTracking()
                    .Where(s => s.AthleteId == athleteId && s.AssessStrength != null)
                    .Select(s => new MyStrengthResultDto
                    {
                        EvaluationId = s.AssessStrengthId,
                        EvaluationDate = s.AssessStrength!.EvaluationDate,
                        Description = s.AssessStrength.Description ?? string.Empty,
                        CoachName = s.AssessStrength.Coach != null
                            ? (s.AssessStrength.Coach.FirstName ?? "") + " " + (s.AssessStrength.Coach.LastName ?? "")
                            : string.Empty,
                        HandMode = s.AssessStrength.HandMode,
                        Hand = s.AssessStrength.Hand,
                        Effectiveness = s.EffectivenessPercentage,
                        Accuracy = s.AccuracyPercentage,
                        EffectiveThrows = s.EffectiveThrow,
                        FailedThrows = s.FailedThrow,
                        ShortEffectiveness = s.ShortEffectivenessPercentage,
                        MediumEffectiveness = s.MediumEffectivenessPercentage,
                        LongEffectiveness = s.LongEffectivenessPercentage,
                        ShortAccuracy = s.ShortAccuracyPercentage,
                        MediumAccuracy = s.MediumAccuracyPercentage,
                        LongAccuracy = s.LongAccuracyPercentage,
                    })
                    .ToListAsync(ct);

                var direction = await context.DirectionStatistics.AsNoTracking()
                    .Where(s => s.AthleteId == athleteId && s.AssessDirection != null)
                    .Select(s => new MyDirectionResultDto
                    {
                        EvaluationId = s.AssessDirectionId,
                        EvaluationDate = s.AssessDirection!.EvaluationDate,
                        Description = s.AssessDirection.Description ?? string.Empty,
                        CoachName = s.AssessDirection.Coach != null
                            ? (s.AssessDirection.Coach.FirstName ?? "") + " " + (s.AssessDirection.Coach.LastName ?? "")
                            : string.Empty,
                        HandMode = s.AssessDirection.HandMode,
                        Hand = s.AssessDirection.Hand,
                        Effectiveness = s.EffectivenessPercentage,
                        Accuracy = s.AccuracyPercentage,
                        EffectiveThrows = s.EffectiveThrow,
                        FailedThrows = s.FailedThrow,
                        ShortEffectiveness = s.ShortEffectivenessPercentage,
                        MediumEffectiveness = s.MediumEffectivenessPercentage,
                        LongEffectiveness = s.LongEffectivenessPercentage,
                        DeviatedLeftPercentage = s.DeviatedLeftPercentage,
                        DeviatedRightPercentage = s.DeviatedRightPercentage,
                    })
                    .ToListAsync(ct);

                // SAREMAS+: puntaje propio del atleta en cada evaluación terminada.
                var saremasRows = await context.SaremasThrows.AsNoTracking()
                    .Where(t => t.AthleteId == athleteId && t.Status
                                && t.SaremasEvaluation != null && t.SaremasEvaluation.State == "Completed")
                    .GroupBy(t => new
                    {
                        t.SaremasEvalId,
                        t.SaremasEvaluation!.EvaluationDate,
                        t.SaremasEvaluation.Description,
                        t.SaremasEvaluation.CoachId,
                        t.SaremasEvaluation.HandMode,
                        HandSetup = t.SaremasEvaluation.Hand,
                    })
                    .Select(g => new
                    {
                        g.Key.SaremasEvalId,
                        g.Key.EvaluationDate,
                        g.Key.Description,
                        g.Key.CoachId,
                        g.Key.HandMode,
                        g.Key.HandSetup,
                        Total = g.Sum(t => t.ScoreValue ?? t.ScoreObtained),
                        Throws = g.Count(),
                    })
                    .ToListAsync(ct);

                var coachIds = saremasRows.Select(r => r.CoachId).Distinct().ToList();
                var coaches = await context.Users.AsNoTracking()
                    .Where(u => coachIds.Contains(u.UserId))
                    .Select(u => new { u.UserId, Name = (u.FirstName ?? "") + " " + (u.LastName ?? "") })
                    .ToDictionaryAsync(u => u.UserId, u => u.Name, ct);

                var saremas = saremasRows.Select(r => new MySaremasResultDto
                {
                    EvaluationId = r.SaremasEvalId,
                    EvaluationDate = r.EvaluationDate,
                    Description = r.Description ?? string.Empty,
                    CoachName = coaches.TryGetValue(r.CoachId, out var name) ? name.Trim() : string.Empty,
                    HandMode = r.HandMode,
                    Hand = r.HandSetup,
                    TotalScore = (int)Math.Round(r.Total, MidpointRounding.AwayFromZero),
                    Throws = r.Throws,
                    AverageScore = r.Throws == 0 ? 0 : Math.Round(r.Total / r.Throws, 2),
                    MaxScore = r.Throws * SaremasMaxPerThrow,
                }).ToList();

                var components = await context.SaremasThrows.AsNoTracking()
                    .Where(t => t.AthleteId == athleteId && t.Status
                                && t.SaremasEvaluation != null && t.SaremasEvaluation.State == "Completed")
                    .GroupBy(t => t.TechnicalComponent)
                    .Select(g => new { Component = g.Key, Average = g.Average(t => t.ScoreValue ?? t.ScoreObtained), Throws = g.Count() })
                    .ToListAsync(ct);

                // Resultado con cada mano (derecha / izquierda) de cada evaluación.
                await FillHandsAsync(HandStatsService.Strength, strength, athleteId, ct);
                await FillHandsAsync(HandStatsService.Direction, direction, athleteId, ct);
                await FillHandsAsync(HandStatsService.Saremas, saremas, athleteId, ct);

                var result = new MyEvaluationsDto
                {
                    AthleteId = athleteId,
                    AthleteName = $"{user.FirstName} {user.LastName}".Trim(),
                    Strength = strength.Select(Trim).OrderBy(e => e.EvaluationDate).ToList(),
                    Direction = direction.Select(Trim).OrderBy(e => e.EvaluationDate).ToList(),
                    Saremas = saremas.OrderBy(e => e.EvaluationDate).ToList(),
                    SaremasComponents = components
                        .Where(c => !string.IsNullOrWhiteSpace(c.Component))
                        .Select(c => new MySaremasComponentDto
                        {
                            Component = c.Component,
                            Average = Math.Round(c.Average, 2),
                            Throws = c.Throws,
                        })
                        .OrderBy(c => c.Component)
                        .ToList(),
                };
                return ResponseContract<MyEvaluationsDto>.Ok(result, "Evaluaciones del atleta");
            }
            catch (Exception e)
            {
                logger.LogError(e, "Error al obtener las evaluaciones del atleta {AthleteId}", athleteId);
                return ResponseContract<MyEvaluationsDto>.Fail("No se pudieron cargar tus evaluaciones.");
            }
        }

        private async Task FillHandsAsync<T>(string type, List<T> items, Guid athleteId, CancellationToken ct)
            where T : MyEvaluationBaseDto
        {
            var ids = items.Where(i => i.HandMode != null || i.Hand != null).Select(i => i.EvaluationId).Distinct().ToList();
            if (ids.Count == 0) return;
            var hands = await handStats.ForAthleteAsync(type, ids, athleteId, ct);
            foreach (var item in items)
                if (hands.TryGetValue(item.EvaluationId, out var list))
                    item.Hands = list;
        }

        private static T Trim<T>(T dto) where T : MyEvaluationBaseDto
        {
            dto.CoachName = dto.CoachName.Trim();
            return dto;
        }
    }
}
