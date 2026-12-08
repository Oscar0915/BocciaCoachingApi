namespace BocciaCoaching.Models.DTO.Session;

/// <summary>ES: Tarjeta de una sesión en el tablero "En vivo" del entrenador.</summary>
public class LiveTrainingSummaryDto
{
    public Guid TrainingSessionId { get; set; }
    public Guid AthleteId { get; set; }
    public string AthleteName { get; set; } = string.Empty;
    public string? AthleteImage { get; set; }
    public Guid TeamId { get; set; }
    public string? TeamName { get; set; }
    public string DayOfWeek { get; set; } = string.Empty;
    public DateTime Date { get; set; }
    /// <summary>ES: Hora programada "HH:mm" y posición entre las sesiones del atleta ese día.</summary>
    public string? ScheduledTime { get; set; }
    public int DayIndex { get; set; } = 1;
    public int DayCount { get; set; } = 1;

    /// <summary>ES: "en_proceso", "programada" (de hoy, aún sin iniciar) o "finalizada".</summary>
    public string State { get; set; } = "programada";
    public int PlannedMinutes { get; set; }
    public DateTime? StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    /// <summary>ES: Segundos transcurridos al momento de la respuesta (con <see cref="ServerTime"/> el cliente sigue contando).</summary>
    public int ElapsedSeconds { get; set; }
    public DateTime ServerTime { get; set; }
    public DateTime? LastActivityAt { get; set; }
    /// <summary>ES: En curso pero sin registrar nada hace más de 15 minutos.</summary>
    public bool Idle { get; set; }

    public int? StartFatigueRpe { get; set; }
    /// <summary>ES: Intensidad que esperaba el entrenador (RPE 0-10).</summary>
    public int? PlannedRpe { get; set; }
    /// <summary>ES: RPE de la sesión que reportó el atleta al terminar.</summary>
    public int? SessionRpe { get; set; }
    public int SectionsTotal { get; set; }
    public int SectionsDone { get; set; }
    public int SectionsSkipped { get; set; }
    public int ThrowsPlanned { get; set; }
    public int ThrowsDone { get; set; }
    public int Hits { get; set; }
    public int HitsThrows { get; set; }
    public double? Effectiveness { get; set; }
    /// <summary>ES: Aciertos que contó el entrenador y lanzamientos de esas tandas.</summary>
    public int CoachHits { get; set; }
    public int CoachHitsThrows { get; set; }
    /// <summary>ES: La inició el entrenador desde su dispositivo.</summary>
    public bool StartedByCoach { get; set; }

    public int PartsTotal { get; set; }
    public int PartsDone { get; set; }
    /// <summary>ES: Bloques que el entrenador ya calificó.</summary>
    public int PartsRated { get; set; }
    public string? CurrentPart { get; set; }
    public string? CurrentSection { get; set; }
    /// <summary>ES: Último RPE de bloque que reportó el atleta.</summary>
    public int? LastPartRpe { get; set; }
}

/// <summary>ES: Sesión en vivo con todos sus bloques y ejercicios.</summary>
public sealed class LiveTrainingDto : LiveTrainingSummaryDto
{
    public string? MacrocycleName { get; set; }
    public int MicrocycleNumber { get; set; }
    public List<LivePartDto> Parts { get; set; } = new();
    public int PhotosCount { get; set; }

    /// <summary>ES: Retroalimentación final del atleta (al terminar).</summary>
    public int? AthleteRpe { get; set; }
    public int? AthleteSatisfaction { get; set; }
    public string? AthleteFeedback { get; set; }
}

public sealed class LivePartDto
{
    public Guid SessionPartId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Order { get; set; }
    public bool IsTheory { get; set; }
    /// <summary>ES: "pendiente", "en_curso" o "terminado".</summary>
    public string State { get; set; } = "pendiente";
    public int DurationSeconds { get; set; }
    public int ThrowsPlanned { get; set; }
    public int ThrowsDone { get; set; }
    public int Hits { get; set; }
    public int HitsThrows { get; set; }
    public int CoachHits { get; set; }
    public int CoachHitsThrows { get; set; }
    public List<LiveSectionDto> Sections { get; set; } = new();

    /// <summary>ES: Lo que reportó el atleta al cerrar el bloque.</summary>
    public int? AthleteRpe { get; set; }
    public int? AthleteScore { get; set; }
    public string? PhotoUrl { get; set; }
    public DateTime? AthleteAt { get; set; }

    /// <summary>ES: Calificación del entrenador.</summary>
    public int? CoachRpe { get; set; }
    public int? CoachScore { get; set; }
    public string? CoachNote { get; set; }
    public DateTime? CoachRatedAt { get; set; }
}

public sealed class LiveSectionDto
{
    public Guid SessionSectionId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Throws { get; set; }
    /// <summary>ES: "pendiente", "terminada" o "no_realizada".</summary>
    public string Status { get; set; } = "pendiente";
    public int? Hits { get; set; }
    /// <summary>ES: Aciertos que contó el entrenador.</summary>
    public int? CoachHits { get; set; }
    public DateTime? StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public int Seconds { get; set; }
    public bool Current { get; set; }
}

/// <summary>ES: Hora programada de una sesión ("HH:mm"). Null la borra.</summary>
public sealed class SessionTimeDto
{
    public string? Time { get; set; }
}

/// <summary>ES: Aciertos de una tanda contados por el entrenador. Null los borra.</summary>
public sealed class CoachHitsDto
{
    public int? Hits { get; set; }
}

/// <summary>ES: Calificación del entrenador de un bloque. Todo en null la borra.</summary>
public sealed class CoachPartRatingDto
{
    /// <summary>ES: RPE observado, 0 (nada) a 10 (máximo).</summary>
    public int? Rpe { get; set; }
    /// <summary>ES: Calidad de ejecución, 1 (mal) a 5 (excelente).</summary>
    public int? Score { get; set; }
    public string? Note { get; set; }
}

/// <summary>ES: Atleta vs. entrenador: RPE y calidad de cada componente en un periodo.</summary>
public sealed class RatingComparisonDto
{
    public Guid AthleteId { get; set; }
    public string AthleteName { get; set; } = string.Empty;
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public int Sessions { get; set; }
    /// <summary>ES: Bloques con calificación de los dos.</summary>
    public int Pairs { get; set; }
    public RatingAgreementDto Overall { get; set; } = new();
    public List<ComponentComparisonDto> Components { get; set; } = new();
    public List<SessionComparisonDto> SessionsDetail { get; set; } = new();
}

public sealed class RatingAgreementDto
{
    public double? AthleteRpe { get; set; }
    public double? CoachRpe { get; set; }
    /// <summary>ES: Promedio de (atleta − entrenador): positivo = el atleta lo sintió más duro.</summary>
    public double? RpeGap { get; set; }
    /// <summary>ES: % de bloques en que el RPE difiere a lo sumo 1 punto.</summary>
    public double? RpeAgreement { get; set; }
    public double? AthleteScore { get; set; }
    public double? CoachScore { get; set; }
    /// <summary>ES: Promedio de (atleta − entrenador): positivo = el atleta se calificó mejor.</summary>
    public double? ScoreGap { get; set; }
    /// <summary>ES: % de bloques en que la calidad coincide exactamente.</summary>
    public double? ScoreAgreement { get; set; }
    public int RpePairs { get; set; }
    public int ScorePairs { get; set; }
}

public sealed class ComponentComparisonDto
{
    public string Component { get; set; } = string.Empty;
    public int Blocks { get; set; }
    public RatingAgreementDto Agreement { get; set; } = new();
}

public sealed class SessionComparisonDto
{
    public Guid TrainingSessionId { get; set; }
    public DateTime Date { get; set; }
    public List<PartComparisonDto> Parts { get; set; } = new();
}

public sealed class PartComparisonDto
{
    public Guid SessionPartId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int? AthleteRpe { get; set; }
    public int? CoachRpe { get; set; }
    public int? AthleteScore { get; set; }
    public int? CoachScore { get; set; }
    public string? CoachNote { get; set; }
}
