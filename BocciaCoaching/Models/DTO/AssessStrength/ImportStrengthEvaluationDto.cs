namespace BocciaCoaching.Models.DTO.AssessStrength
{
    /// <summary>
    /// ES: Evaluación de fuerza hecha a mano (planilla de Excel "CONTROL FUERZA") que se
    /// carga al histórico del atleta. Se guarda ya terminada y sin posición de la bola.
    /// </summary>
    public class ImportStrengthEvaluationDto
    {
        public Guid TeamId { get; set; }
        public Guid AthleteId { get; set; }
        /// <summary>ES: Fecha en que se hizo la prueba (solo cuenta el día).</summary>
        public DateTime EvaluationDate { get; set; }
        /// <summary>ES: derecha | izquierda | null (sin especificar).</summary>
        public string? Hand { get; set; }
        public string? Description { get; set; }
        /// <summary>ES: Nombre del archivo de origen, para la descripción por defecto.</summary>
        public string? FileName { get; set; }
        public List<ImportStrengthThrowDto> Throws { get; set; } = new();
    }

    public class ImportStrengthThrowDto
    {
        public int ThrowOrder { get; set; }
        /// <summary>ES: Cajón 1-18; 0 = no registrado (formato anterior de 34 lanzamientos).</summary>
        public int BoxNumber { get; set; }
        public decimal TargetDistance { get; set; }
        /// <summary>ES: Calificación 0-5.</summary>
        public decimal ScoreObtained { get; set; }
        /// <summary>ES: Desviación lateral -5..5 (negativo izquierda, positivo derecha; null = no se midió).</summary>
        public int? Deviation { get; set; }
    }

    public class ImportStrengthResultDto
    {
        public Guid AssessStrengthId { get; set; }
        public DateTime EvaluationDate { get; set; }
        public int EffectiveThrow { get; set; }
        public double EffectivenessPercentage { get; set; }
        public double AccuracyPercentage { get; set; }
    }
}
