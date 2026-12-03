using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Macrocycle;
using BocciaCoaching.Models.Entities;

namespace BocciaCoaching.Services.Interfaces
{
    public interface IMacrocycleService
    {
        Task<ResponseContract<MacrocycleResponseDto>> CreateMacrocycle(CreateMacrocycleDto dto);
        Task<ResponseContract<List<MacrocycleSummaryDto>>> GetByAthlete(Guid athleteId);
        Task<ResponseContract<List<MacrocycleSummaryDto>>> GetByTeam(Guid teamId);
        Task<ResponseContract<MacrocycleResponseDto>> GetById(Guid macrocycleId);
        Task<ResponseContract<MacrocycleResponseDto>> UpdateMacrocycle(UpdateMacrocycleDto dto);
        Task<ResponseContract<bool>> DeleteMacrocycle(Guid macrocycleId);
        Task<ResponseContract<MacrocycleResponseDto>> AddEvent(AddMacrocycleEventDto dto);
        Task<ResponseContract<MacrocycleResponseDto>> UpdateEvent(UpdateMacrocycleEventDto dto);
        Task<ResponseContract<MacrocycleResponseDto>> DeleteEvent(Guid eventId);
        Task<ResponseContract<bool>> UpdateMicrocycle(UpdateMicrocycleDto dto);
        Task<ResponseContract<List<MacrocycleSummaryDto>>> GetCoachMacrocycles(Guid coachId);
        Task<ResponseContract<MacrocycleResponseDto>> DuplicateMacrocycle(Guid macrocycleId, DuplicateMacrocycleDto dto);

        /// <summary>
        /// Actualiza los días (porcentajes de lanzamiento por día de la semana) de un microciclo concreto.
        /// Reemplaza completamente los días actuales.
        /// </summary>
        Task<ResponseContract<bool>> UpdateMicycleDays(UpdateMicycleDaysDto dto);

        /// <summary>Cambia nombre o tipo de una etapa. Se conserva al recalcular si sus fechas no cambian.</summary>
        Task<ResponseContract<MacrocycleResponseDto>> UpdatePeriod(UpdateMacrocyclePeriodDto dto);

        /// <summary>Cambia nombre, tipo u objetivo de un mesociclo. Se conserva al recalcular si sus fechas no cambian.</summary>
        Task<ResponseContract<MacrocycleResponseDto>> UpdateMesocycle(UpdateMesocycleDto dto);

        /// <summary>Replanifica el macrociclo con el modelo indicado ("bloques" o "clasico").</summary>
        Task<ResponseContract<MacrocycleResponseDto>> ChangePlanningModel(ChangePlanningModelDto dto);

        /// <summary>Lista liviana de los macrociclos de un equipo (sin semanas).</summary>
        Task<ResponseContract<List<MacrocycleOverviewDto>>> GetTeamOverview(Guid teamId);

        /// <summary>
        /// Sincroniza los eventos que vienen del macrociclo general del equipo (los marcados con
        /// TeamEventId) y recalcula la estructura una vez.
        /// </summary>
        Task<ResponseContract<(int Added, int Updated, int Removed, List<string> Skipped)>> SyncTeamEventsAsync(
            Guid macrocycleId, IReadOnlyList<MacrocycleEvent> teamEvents);
    }
}

