using BocciaCoaching.Data;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Sharing
{
    /// <summary>
    /// ES: Evaluaciones de un atleta en todos sus equipos, solo con sus propios lanzamientos (aunque la
    /// evaluación haya sido de varios). Las usan "compartir información" y el historial del atleta.
    /// </summary>
    public static class AthleteEvaluations
    {
        /// <summary>
        /// ES: Evaluaciones del atleta (solo sus lanzamientos). <paramref name="teams"/> limita a esos equipos;
        /// <paramref name="only"/> a evaluaciones concretas.
        /// </summary>
        public static async Task<List<ShareEvaluationDto>> ListAsync(ApplicationDbContext context, Guid athleteId, List<Guid>? teams,
            HashSet<(string, Guid)>? only, CancellationToken ct)
        {
            // Filas planas (solo del atleta) y se agrupan en memoria.
            var strength = await context.EvaluationDetailStrengths.AsNoTracking()
                .Where(d => d.AthleteId == athleteId && d.Status && (teams == null || teams.Contains(d.AssessStrength.TeamId)))
                .Select(d => new EvalRow("strength", d.AssessStrengthId, d.AssessStrength.TeamId, d.AssessStrength.EvaluationDate, d.AssessStrength.Description,
                    d.AssessStrength.Team!.NameTeam, (double)(d.ScoreObtained ?? 0)))
                .ToListAsync(ct);
            var direction = await context.EvaluationDetailDirections.AsNoTracking()
                .Where(d => d.AthleteId == athleteId && d.Status && (teams == null || teams.Contains(d.AssessDirection.TeamId)))
                .Select(d => new EvalRow("direction", d.AssessDirectionId, d.AssessDirection.TeamId, d.AssessDirection.EvaluationDate, d.AssessDirection.Description,
                    d.AssessDirection.Team!.NameTeam, (double)(d.ScoreObtained ?? 0)))
                .ToListAsync(ct);
            var saremas = await context.SaremasThrows.AsNoTracking()
                .Where(t => t.AthleteId == athleteId && t.Status && (teams == null || teams.Contains(t.SaremasEvaluation!.TeamId)))
                .Select(t => new EvalRow("saremas", t.SaremasEvalId, t.SaremasEvaluation!.TeamId, t.SaremasEvaluation!.EvaluationDate, t.SaremasEvaluation.Description,
                    t.SaremasEvaluation.Team!.NameTeam, t.ScoreValue ?? t.ScoreObtained))
                .ToListAsync(ct);

            var list = strength.Concat(direction).Concat(saremas)
                .Where(r => only == null || only.Contains((r.Kind, r.Id)))
                .GroupBy(r => (r.Kind, r.Id))
                .Select(g => new ShareEvaluationDto
                {
                    Kind = g.Key.Kind,
                    Id = g.Key.Id,
                    TeamId = g.First().TeamId,
                    Date = g.First().Date,
                    Description = g.First().Description,
                    TeamName = g.First().Team,
                    Throws = g.Count(),
                    Points = (int)Math.Round(g.Sum(r => r.Score)),
                })
                .OrderByDescending(e => e.Date)
                .ToList();
            foreach (var e in list) e.Percent = e.Throws == 0 ? null : Math.Round(e.Points * 100.0 / (e.Throws * 5), 1);
            return list;
        }

        private sealed record EvalRow(string Kind, Guid Id, Guid TeamId, DateTime Date, string? Description, string? Team, double Score);

        /// <summary>ES: Lanzamientos del atleta en una evaluación (strength | direction | saremas).</summary>
        public static async Task<List<ShareThrowDto>> ThrowsAsync(ApplicationDbContext context, Guid athleteId, string kind, Guid id,
            CancellationToken ct)
        {
            return kind switch
            {
                "strength" => await context.EvaluationDetailStrengths.AsNoTracking()
                    .Where(d => d.AssessStrengthId == id && d.AthleteId == athleteId && d.Status)
                    .OrderBy(d => d.ThrowOrder)
                    .Select(d => new ShareThrowDto
                    {
                        Order = d.ThrowOrder, Box = d.BoxNumber, Distance = (double?)d.TargetDistance,
                        Score = (double?)d.ScoreObtained, Deviation = d.Deviation, Observations = d.Observations,
                    }).ToListAsync(ct),
                "direction" => await context.EvaluationDetailDirections.AsNoTracking()
                    .Where(d => d.AssessDirectionId == id && d.AthleteId == athleteId && d.Status)
                    .OrderBy(d => d.ThrowOrder)
                    .Select(d => new ShareThrowDto
                    {
                        Order = d.ThrowOrder, Box = d.BoxNumber, Distance = (double?)d.TargetDistance,
                        Score = (double?)d.ScoreObtained, Observations = d.Observations,
                    }).ToListAsync(ct),
                _ => await context.SaremasThrows.AsNoTracking()
                    .Where(t => t.SaremasEvalId == id && t.AthleteId == athleteId && t.Status)
                    .OrderBy(t => t.ThrowNumber)
                    .Select(t => new ShareThrowDto
                    {
                        Order = t.ThrowNumber, Score = t.ScoreValue ?? t.ScoreObtained, Component = t.TechnicalComponent,
                        Diagonal = t.Diagonal, Observations = t.Observations,
                    }).ToListAsync(ct),
            };
        }
    }
}
