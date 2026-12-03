using BocciaCoaching.Models.DTO.AssessStrength;
using BocciaCoaching.Models.Entities;

namespace BocciaCoaching.Repositories.Interfaces.IAssesstStrength;

public interface IValidationsAssetsStrength
{
    Task<bool> IsUpdateDetailAssessStrength(
        RequestAddDetailToEvaluationForAthlete requestAddDetailToEvaluationForAthlete);

    Task<bool> IsActiveTeam(Team team);

    /// <summary>ES: Modalidad de mano de la evaluación (una | ambas) y la mano si es una sola.</summary>
    Task<(string? Mode, string? Hand)> GetHandSetupAsync(Guid assessStrengthId);

}