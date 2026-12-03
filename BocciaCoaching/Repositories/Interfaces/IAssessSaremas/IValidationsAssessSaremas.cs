using BocciaCoaching.Models.DTO.AssessSaremas;

namespace BocciaCoaching.Repositories.Interfaces.IAssessSaremas
{
    public interface IValidationsAssessSaremas
    {
        Task<bool> IsThrowDuplicateAsync(RequestAddSaremasDetailDto dto);

        /// <summary>ES: Modalidad de mano de la evaluación (una | ambas) y la mano si es una sola.</summary>
        Task<(string? Mode, string? Hand)> GetHandSetupAsync(Guid saremasEvalId);
    }
}

