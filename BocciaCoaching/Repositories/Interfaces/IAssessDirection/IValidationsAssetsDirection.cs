using BocciaCoaching.Models.DTO.AssessDirection;
using BocciaCoaching.Models.Entities;

namespace BocciaCoaching.Repositories.Interfaces.IAssessDirection;

public interface IValidationsAssetsDirection
{
    Task<bool> IsUpdateDetailAssessDirection(
        RequestAddDetailToDirectionEvaluation requestAddDetailToDirectionEvaluation);

    Task<bool> IsActiveTeam(Team team);

    /// <summary>ES: Modalidad de mano de la evaluación (una | ambas) y la mano si es una sola.</summary>
    Task<(string? Mode, string? Hand)> GetHandSetupAsync(Guid assessDirectionId);
}

