namespace BocciaCoaching.Models.DTO.Session
{
    public class TrainingSessionResponseDto
    {
        public Guid TrainingSessionId { get; set; }
        public Guid MicrocycleId { get; set; }
        public string DayOfWeek { get; set; } = string.Empty;
        public int Duration { get; set; }
        public string Status { get; set; } = string.Empty;
        public DateTime? StartTime { get; set; }
        public DateTime? EndTime { get; set; }
        public string? PhotoEvidence1 { get; set; }
        public string? PhotoEvidence2 { get; set; }
        public string? PhotoEvidence3 { get; set; }
        public string? PhotoEvidence4 { get; set; }

        /// <summary>Fatiga percibida (RPE 0-10) al iniciar la sesión.</summary>
        public int? StartFatigueRpe { get; set; }

        /// <summary>Intensidad que esperaba el entrenador (RPE 0-10).</summary>
        public int? PlannedRpe { get; set; }

        /// <summary>Hora programada "HH:mm" y posición entre las sesiones del mismo día.</summary>
        public string? ScheduledTime { get; set; }

        /// <summary>Retroalimentación del atleta al terminar.</summary>
        public int? AthleteRpe { get; set; }
        public int? AthleteSatisfaction { get; set; }
        public string? AthleteFeedback { get; set; }
        public DateTime? FeedbackAt { get; set; }
        public double? StartDistanceMeters { get; set; }
        public double ThrowPercentage { get; set; }
        public int TotalThrowsBase { get; set; }
        public int MaxThrows { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        public List<SessionPartResponseDto> Parts { get; set; } = new();
    }

    public class SessionPartResponseDto
    {
        public Guid SessionPartId { get; set; }
        public string Name { get; set; } = string.Empty;
        public int Order { get; set; }
        public DateTime CreatedAt { get; set; }

        /// <summary>ES: Cuestionario del bloque teórico (null si es un bloque práctico).</summary>
        public Guid? QuizId { get; set; }

        /// <summary>ES: RPE (0-10) del atleta al terminar el bloque y su foto de evidencia.</summary>
        public int? AthleteRpe { get; set; }
        public string? PhotoEvidence { get; set; }
        /// <summary>ES: Cómo le salió el bloque según el atleta (1-5).</summary>
        public int? AthleteScore { get; set; }
        /// <summary>ES: Calificación del entrenador: RPE observado (0-10), calidad (1-5) y nota.</summary>
        public int? CoachRpe { get; set; }
        public int? CoachScore { get; set; }
        public string? CoachNote { get; set; }
        public DateTime? CoachRatedAt { get; set; }
        public List<SessionSectionResponseDto> Sections { get; set; } = new();
    }

    public class SessionSectionResponseDto
    {
        public Guid SessionSectionId { get; set; }
        public Guid SessionPartId { get; set; }
        public string Name { get; set; } = string.Empty;
        public int NumberOfThrows { get; set; }
        public string Status { get; set; } = string.Empty;
        public bool IsOwnDiagonal { get; set; }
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
        /// <summary>Aciertos de la tanda (los reporta el atleta).</summary>
        public int? Hits { get; set; }

        /// <summary>ES: Tandas: las del mismo ejercicio comparten SetGroupId (null en sesiones anteriores).</summary>
        public Guid? SetGroupId { get; set; }
        public int? SetIndex { get; set; }
        public int? SetCount { get; set; }
        /// <summary>ES: Lanzamientos por tanda elegidos (0 = sin dividir).</summary>
        public int? SetSize { get; set; }

        /// <summary>ES: Bola blanca en cm (X 0–600, Y desde la línea de lanzamiento).</summary>
        public int? JackX { get; set; }
        public int? JackY { get; set; }

        /// <summary>ES: Meta: "volumen" o "aciertos", aciertos mínimos por tanda, aciertos pedidos y tope.</summary>
        public string? GoalMode { get; set; }
        public int? MinHits { get; set; }
        public int? TargetHits { get; set; }
        public int? PlannedThrows { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public class TrainingSessionSummaryDto
    {
        public Guid TrainingSessionId { get; set; }
        public Guid MicrocycleId { get; set; }
        public string DayOfWeek { get; set; } = string.Empty;
        public int Duration { get; set; }
        public string Status { get; set; } = string.Empty;
        public double ThrowPercentage { get; set; }
        public int MaxThrows { get; set; }
        public int TotalParts { get; set; }
        public int TotalSections { get; set; }
        public DateTime CreatedAt { get; set; }
        /// <summary>Hora programada "HH:mm" (opcional).</summary>
        public string? ScheduledTime { get; set; }
    }
}

