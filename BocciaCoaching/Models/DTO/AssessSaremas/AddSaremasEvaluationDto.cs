namespace BocciaCoaching.Models.DTO.AssessSaremas
{
    public class AddSaremasEvaluationDto
    {
        public required string Description { get; set; }
        public required Guid TeamId { get; set; }
        public required Guid CoachId { get; set; }

        /// <summary>ES: una | ambas (ambas = el atleta lanza en cada zona con la derecha y luego con la izquierda).</summary>
        public string? HandMode { get; set; }
        /// <summary>ES: derecha | izquierda (solo con una mano).</summary>
        public string? Hand { get; set; }

    }
}

