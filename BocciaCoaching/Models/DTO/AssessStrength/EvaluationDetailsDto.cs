using BocciaCoaching.Models.DTO.Statistic;

namespace BocciaCoaching.Models.DTO.AssessStrength
{
    /// <summary>
    /// Detalles completos de una evaluación de fuerza
    /// </summary>
    public class EvaluationDetailsDto
    {
        public Guid AssessStrengthId { get; set; }

        /// <summary>ES: una | ambas (null = una mano).</summary>
        public string? HandMode { get; set; }
        /// <summary>ES: derecha | izquierda (con una mano).</summary>
        public string? Hand { get; set; }

        public DateTime EvaluationDate { get; set; }
        public string? Description { get; set; }
        /// <summary>ES: null = hecha en la app; "excel" = importada.</summary>
        public string? Source { get; set; }
        public string? State { get; set; }
        public string? StateName { get; set; }
        public Guid TeamId { get; set; }
        public string? TeamName { get; set; }
        public Guid CoachId { get; set; }
        public string? CoachName { get; set; }
        public string? CoachEmail { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        
        // Lista de atletas participantes
        public List<AthleteInEvaluationDto> Athletes { get; set; } = new List<AthleteInEvaluationDto>();
        
        // Todos los lanzamientos de la evaluación
        public List<EvaluationThrowDto> Throws { get; set; } = new List<EvaluationThrowDto>();
        
        // Estadísticas de los atletas (si la evaluación está terminada)
        public List<AthleteStatisticsDto>? Statistics { get; set; }
    }
}

