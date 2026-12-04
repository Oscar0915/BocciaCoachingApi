namespace BocciaCoaching.Models.DTO.Session
{
    public class UpdateTrainingSessionDto
    {
        public Guid TrainingSessionId { get; set; }

        /// <summary>programada, en_proceso, terminada, finalizada, cancelada</summary>
        public string? Status { get; set; }

        public int? Duration { get; set; }
        public DateTime? StartTime { get; set; }
        public DateTime? EndTime { get; set; }
        public double? ThrowPercentage { get; set; }
        public int? TotalThrowsBase { get; set; }
        public string? DayOfWeek { get; set; }
    }

    public class UpdateSessionSectionDto
    {
        public Guid SessionSectionId { get; set; }
        public string? Name { get; set; }
        public int? NumberOfThrows { get; set; }
        public string? Status { get; set; }
        public bool? IsOwnDiagonal { get; set; }
        public DateTime? StartTime { get; set; }
        public DateTime? EndTime { get; set; }
        public string? Observation { get; set; }

        /// <summary>true = reemplaza el montaje completo (modalidad, cajón, color, distancia y mano), aunque vengan vacíos.</summary>
        public bool ReplaceSetup { get; set; }

        /// <summary>individual | pares | equipos</summary>
        public string? Modality { get; set; }
        /// <summary>Cajón 1-6 (individual 3-4, pares 2-5, equipos 1-6)</summary>
        public int? Box { get; set; }
        /// <summary>roja | azul</summary>
        public string? BallColor { get; set; }
        /// <summary>corta | media | larga</summary>
        public string? Distance { get; set; }
        /// <summary>% con la mano derecha (0-100); el resto con la izquierda</summary>
        public int? RightHandPercent { get; set; }

        /// <summary>ES: Distancia de trabajo en metros (0,5 a 12,5), además de corta/media/larga.</summary>
        public double? Meters { get; set; }
    }

    public class AddSessionSectionDto
    {
        public Guid SessionPartId { get; set; }
        public string Name { get; set; } = string.Empty;
        public int NumberOfThrows { get; set; }
        public bool IsOwnDiagonal { get; set; } = true;
        public DateTime? StartTime { get; set; }
        public DateTime? EndTime { get; set; }
        public string? Observation { get; set; }

        /// <summary>individual | pares | equipos</summary>
        public string? Modality { get; set; }
        /// <summary>Cajón 1-6 (individual 3-4, pares 2-5, equipos 1-6)</summary>
        public int? Box { get; set; }
        /// <summary>roja | azul</summary>
        public string? BallColor { get; set; }
        /// <summary>corta | media | larga</summary>
        public string? Distance { get; set; }
        /// <summary>% con la mano derecha (0-100); el resto con la izquierda</summary>
        public int? RightHandPercent { get; set; }

        /// <summary>ES: Distancia de trabajo en metros (0,5 a 12,5), además de corta/media/larga.</summary>
        public double? Meters { get; set; }
    }
}

