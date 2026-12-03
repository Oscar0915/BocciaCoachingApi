using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.AssessStrength;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Repositories.Interfaces.IAssesstStrength;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Repositories;

public class ValidatiosStrenthRepository: IValidationsAssetsStrength
{
    private readonly ApplicationDbContext _context;

    /// <summary>
    /// 
    /// </summary>
    /// <param name="context"></param>
    public ValidatiosStrenthRepository(ApplicationDbContext context) { _context = context; }

   

    /// <summary>
    /// Validar que el equipo esta activo
    /// </summary>
    public async Task<bool> IsActiveTeam(Team team)
    {
        try
        {
            bool?  isState = await _context.Teams.Where(a =>
                    a.TeamId == team.TeamId)
                .Select(a => a.Status)
                .FirstOrDefaultAsync();
            
            return isState != null;
        }catch(Exception)
        {
            return false;
        }
    }

    public async Task<(string? Mode, string? Hand)> GetHandSetupAsync(Guid assessStrengthId)
    {
        var row = await _context.AssessStrengths.AsNoTracking()
            .Where(a => a.AssessStrengthId == assessStrengthId)
            .Select(a => new { a.HandMode, a.Hand })
            .FirstOrDefaultAsync();
        return (row?.HandMode, row?.Hand);
    }

    public async Task<bool> IsUpdateDetailAssessStrength(
        RequestAddDetailToEvaluationForAthlete requestAddDetailToEvaluationForAthlete)
    {
        try
        {
            var hand = requestAddDetailToEvaluationForAthlete.Hand ?? string.Empty;
            var idUpdate = await _context.EvaluationDetailStrengths.Where(a =>
                a.ThrowOrder == requestAddDetailToEvaluationForAthlete.ThrowOrder
                && a.AssessStrengthId == requestAddDetailToEvaluationForAthlete.AssessStrengthId
                && a.AthleteId == requestAddDetailToEvaluationForAthlete.AthleteId
                && (a.Hand ?? string.Empty) == hand).ToListAsync();
            
            if(idUpdate.Count == 0)
                return false;
            return true;
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
            throw;
        }
    }
    
    /// <summary>
    /// Validar que el equipo esta activo
    /// </summary>
    public void ExampleMethod()
    {
        
    }
    

    
}