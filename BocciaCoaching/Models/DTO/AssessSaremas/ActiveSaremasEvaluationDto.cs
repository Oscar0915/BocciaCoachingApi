namespace BocciaCoaching.Models.DTO.AssessSaremas
{
    public class ActiveSaremasEvaluationDto
    {
        public Guid SaremasEvaluationId { get; set; }

        /// <summary>ES: una | ambas (null = una mano).</summary>
        public string? HandMode { get; set; }
        /// <summary>ES: derecha | izquierda (con una mano).</summary>
        public string? Hand { get; set; }

        public Guid? TemplateId { get; set; }
        public string? TemplateName { get; set; }

        /// <summary>ES: Diseño de la prueba (lanzamientos y rúbricas propias).</summary>
        public SaremasPlanDto Plan { get; set; } = new();

        public DateTime EvaluationDate { get; set; }
        public string? Description { get; set; }
        public string? State { get; set; }
        public Guid TeamId { get; set; }
        public string? TeamName { get; set; }
        public Guid CoachId { get; set; }
        public string? CoachName { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        public List<SaremasAthleteInEvaluationDto> Athletes { get; set; } = new();
        public List<SaremasThrowDto> Throws { get; set; } = new();
    }

    public class SaremasAthleteInEvaluationDto
    {
        public Guid AthleteId { get; set; }
        public string? AthleteName { get; set; }
        public string? AthleteEmail { get; set; }
        public Guid CoachId { get; set; }
        public string? CoachName { get; set; }
    }

    public class SaremasThrowDto
    {
        public Guid SaremasThrowId { get; set; }
        public int ThrowNumber { get; set; }
        /// <summary>ES: derecha | izquierda</summary>
        public string? Hand { get; set; }
        public string Diagonal { get; set; } = string.Empty;
        public string TechnicalComponent { get; set; } = string.Empty;
        public int ScoreObtained { get; set; }
        /// <summary>ES: Puntaje exacto, con decimales (null si solo se guardó el entero).</summary>
        public double? ScoreValue { get; set; }
        public string? Observations { get; set; }
        public string? FailureTags { get; set; }
        public bool Status { get; set; }
        public Guid AthleteId { get; set; }
        public string? AthleteName { get; set; }
        public double? WhiteBallX { get; set; }
        public double? WhiteBallY { get; set; }
        public double? ColorBallX { get; set; }
        public double? ColorBallY { get; set; }
        public double? EstimatedDistance { get; set; }
        public double? LaunchPointX { get; set; }
        public double? LaunchPointY { get; set; }
        public double? DistanceToLaunchPoint { get; set; }
        /// <summary>ES: Posición de la cancha marcada para su grupo de 6 lanzamientos (metros).</summary>
        public double? PositionX { get; set; }
        public double? PositionY { get; set; }
        public DateTime Timestamp { get; set; }
    }
}

