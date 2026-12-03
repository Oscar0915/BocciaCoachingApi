namespace BocciaCoaching.Models.DTO.Macrocycle
{
    /// <summary>Resumen liviano de un macrociclo para listas (sin semanas ni días).</summary>
    public class MacrocycleOverviewDto
    {
        public Guid MacrocycleId { get; set; }
        public string Name { get; set; } = string.Empty;
        public Guid AthleteId { get; set; }
        public string AthleteName { get; set; } = string.Empty;
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public string? Notes { get; set; }
        public Guid CoachId { get; set; }
        public Guid TeamId { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        public int MesocycleCount { get; set; }
        public int WeekCount { get; set; }

        /// <summary>"bloques" o "clasico".</summary>
        public string PlanningModel { get; set; } = "clasico";

        public List<MacrocycleEventResponseDto> Events { get; set; } = new();
        public List<MacrocyclePeriodResponseDto> Periods { get; set; } = new();
    }
}
