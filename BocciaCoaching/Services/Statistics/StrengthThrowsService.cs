using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Statistic;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Statistics
{
    public interface IStrengthThrowsService
    {
        /// <summary>
        /// ES: Evaluaciones de fuerza terminadas del equipo con sus lanzamientos. Con
        /// <paramref name="onlyAthleteId"/> solo devuelve las de ese atleta (vista del atleta).
        /// </summary>
        Task<ResponseContract<TeamStrengthThrowsDto>> GetAsync(Guid teamId, Guid? onlyAthleteId, CancellationToken ct = default);
    }

    public sealed class StrengthThrowsService(ApplicationDbContext context, ILogger<StrengthThrowsService> logger) : IStrengthThrowsService
    {
        private const string Finished = "T";

        public async Task<ResponseContract<TeamStrengthThrowsDto>> GetAsync(Guid teamId, Guid? onlyAthleteId, CancellationToken ct = default)
        {
            try
            {
                var rows = await context.EvaluationDetailStrengths.AsNoTracking()
                    .Where(d => d.AssessStrength.TeamId == teamId && d.AssessStrength.State == Finished
                                && (onlyAthleteId == null || d.AthleteId == onlyAthleteId)
                                && d.ScoreObtained != null && d.TargetDistance != null)
                    .Select(d => new
                    {
                        d.AssessStrengthId,
                        d.AthleteId,
                        d.AssessStrength.EvaluationDate,
                        d.AssessStrength.Source,
                        d.ThrowOrder,
                        d.TargetDistance,
                        d.ScoreObtained,
                        d.Deviation,
                        d.Hand,
                    })
                    .ToListAsync(ct);

                var athleteIds = rows.Select(r => r.AthleteId).Distinct().ToList();
                var names = await context.Users.AsNoTracking()
                    .Where(u => athleteIds.Contains(u.UserId))
                    .Select(u => new { u.UserId, Name = (u.FirstName ?? "") + " " + (u.LastName ?? "") })
                    .ToDictionaryAsync(u => u.UserId, u => u.Name.Trim(), ct);

                var dto = new TeamStrengthThrowsDto
                {
                    TeamId = teamId,
                    Evaluations = rows
                        .GroupBy(r => (r.AssessStrengthId, r.AthleteId))
                        .Select(g =>
                        {
                            var first = g.First();
                            var name = names.GetValueOrDefault(g.Key.AthleteId);
                            return new StrengthThrowsEvaluationDto
                            {
                                AssessStrengthId = g.Key.AssessStrengthId,
                                AthleteId = g.Key.AthleteId,
                                AthleteName = string.IsNullOrWhiteSpace(name) ? "Atleta" : name,
                                Date = first.EvaluationDate,
                                Source = first.Source,
                                Throws = g.OrderBy(r => r.ThrowOrder)
                                    .Select(r => new object?[] { r.ThrowOrder, r.TargetDistance, r.ScoreObtained, r.Deviation, r.Hand })
                                    .ToList(),
                            };
                        })
                        .OrderBy(e => e.Date)
                        .ToList(),
                };
                return ResponseContract<TeamStrengthThrowsDto>.Ok(dto);
            }
            catch (Exception e)
            {
                logger.LogError(e, "Error al obtener los lanzamientos de fuerza del equipo {TeamId}", teamId);
                return ResponseContract<TeamStrengthThrowsDto>.Fail("No se pudieron cargar los lanzamientos de fuerza.");
            }
        }
    }
}
