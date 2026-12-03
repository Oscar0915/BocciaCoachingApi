namespace BocciaCoaching.Models.DTO.AssessSaremas
{
    public class SaremasEvaluationDetailsDto
    {
        public Guid SaremasEvaluationId { get; set; }

        /// <summary>ES: una | ambas (null = una mano).</summary>
        public string? HandMode { get; set; }
        /// <summary>ES: derecha | izquierda (con una mano).</summary>
        public string? Hand { get; set; }

        public DateTime EvaluationDate { get; set; }
        public string? Description { get; set; }
        public string? State { get; set; }
        public Guid TeamId { get; set; }
        public string? TeamName { get; set; }
        public Guid CoachId { get; set; }
        public string? CoachName { get; set; }
        public int? TotalScore { get; set; }
        public double? AverageScore { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        public List<SaremasAthleteInEvaluationDto> Athletes { get; set; } = new();
        public List<SaremasThrowDto> Throws { get; set; } = new();
    }
}

