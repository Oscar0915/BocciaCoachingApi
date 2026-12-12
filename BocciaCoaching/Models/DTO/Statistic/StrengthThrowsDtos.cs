namespace BocciaCoaching.Models.DTO.Statistic
{
    /// <summary>
    /// ES: Todas las evaluaciones de fuerza terminadas de un equipo con sus lanzamientos, para
    /// el análisis de la app (filtra por atleta, período y mano sin volver a consultar).
    /// </summary>
    public class TeamStrengthThrowsDto
    {
        public Guid TeamId { get; set; }
        public List<StrengthThrowsEvaluationDto> Evaluations { get; set; } = new();
    }

    /// <summary>ES: Una evaluación de un atleta (una evaluación con varios atletas da varias filas).</summary>
    public class StrengthThrowsEvaluationDto
    {
        public Guid AssessStrengthId { get; set; }
        public Guid AthleteId { get; set; }
        public string AthleteName { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        /// <summary>ES: null = hecha en la app; "excel" = importada.</summary>
        public string? Source { get; set; }

        /// <summary>
        /// ES: Lanzamientos compactos: [orden, distancia, nota, desviación, mano].
        /// Desviación -5..5 o null; mano 'derecha' | 'izquierda' | null.
        /// </summary>
        public List<object?[]> Throws { get; set; } = new();
    }
}
