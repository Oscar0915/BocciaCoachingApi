using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.AssessSaremas;
using BocciaCoaching.Repositories.Interfaces.IAssessSaremas;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Repositories.AssessSaremas
{
    public class ValidationsAssessSaremasRepository : IValidationsAssessSaremas
    {
        private readonly ApplicationDbContext _context;

        public ValidationsAssessSaremasRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<bool> IsThrowDuplicateAsync(RequestAddSaremasDetailDto dto)
        {
            var hand = dto.Hand ?? string.Empty;
            return await _context.SaremasThrows.AnyAsync(t =>
                t.SaremasEvalId == dto.SaremasEvalId &&
                t.AthleteId == dto.AthleteId &&
                t.ThrowNumber == dto.ThrowNumber &&
                (t.Hand ?? string.Empty) == hand);
        }

        public async Task<(string? Mode, string? Hand)> GetHandSetupAsync(Guid saremasEvalId)
        {
            var row = await _context.SaremasEvaluations.AsNoTracking()
                .Where(e => e.SaremasEvaluationId == saremasEvalId)
                .Select(e => new { e.HandMode, e.Hand })
                .FirstOrDefaultAsync();
            return (row?.HandMode, row?.Hand);
        }

        public async Task<int> GetPlanCountAsync(Guid saremasEvalId)
        {
            var json = await _context.SaremasEvaluations.AsNoTracking()
                .Where(e => e.SaremasEvaluationId == saremasEvalId)
                .Select(e => e.PlanJson)
                .FirstOrDefaultAsync();
            return BocciaCoaching.Services.SaremasDesign.SaremasPlans.Count(json);
        }
    }
}

