namespace BocciaCoaching.Models.DTO.Session;

/// <summary>ES: Racha y progreso del atleta (sesiones programadas cumplidas seguidas).</summary>
public sealed class TrainingStreakDto
{
    /// <summary>ES: Sesiones programadas terminadas seguidas, sin saltarse ninguna.</summary>
    public int CurrentStreak { get; set; }
    public int BestStreak { get; set; }
    public int TotalCompleted { get; set; }
    public int TotalMinutes { get; set; }
    public int TotalThrows { get; set; }

    /// <summary>ES: Experiencia: 10 por ejercicio hecho y 50 por sesión terminada.</summary>
    public int Xp { get; set; }
    public int Level { get; set; }
    public int LevelXp { get; set; }
    public int LevelGoal { get; set; }

    public int WeekScheduled { get; set; }
    public int WeekCompleted { get; set; }

    /// <summary>ES: Lunes a domingo de la semana actual.</summary>
    public List<StreakDayDto> Week { get; set; } = new();

    public TrainingSessionCardDto? Current { get; set; }
    public List<TrainingSessionCardDto> Upcoming { get; set; } = new();
    /// <summary>ES: Todas las sesiones de hoy, en orden (puede haber varias el mismo día).</summary>
    public List<TrainingSessionCardDto> Today { get; set; } = new();
    public List<TrainingSessionCardDto> Recent { get; set; } = new();

    /// <summary>ES: Racha en riesgo: hay una sesión de hoy sin terminar y la racha es mayor que 0.</summary>
    public bool StreakAtRisk { get; set; }
    public string Message { get; set; } = string.Empty;
}

public sealed class StreakDayDto
{
    public DateTime Date { get; set; }
    /// <summary>ES: done | missed | pending | in_progress | rest</summary>
    public string State { get; set; } = "rest";
    public bool IsToday { get; set; }
}

public sealed class TrainingSessionCardDto
{
    public Guid TrainingSessionId { get; set; }
    public DateTime Date { get; set; }
    public string DayOfWeek { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string MacrocycleName { get; set; } = string.Empty;
    public int MicrocycleNumber { get; set; }
    public string MicrocycleType { get; set; } = string.Empty;
    public int Duration { get; set; }
    public int Throws { get; set; }
    public int Sections { get; set; }
    public int SectionsDone { get; set; }
    public int? DurationSeconds { get; set; }
    /// <summary>ES: Hora programada "HH:mm" y posición entre las sesiones de ese día (1 de 2...).</summary>
    public string? ScheduledTime { get; set; }
    public int DayIndex { get; set; } = 1;
    public int DayCount { get; set; } = 1;
}

/// <summary>ES: Sesión lista para el modo entrenamiento (tarjetas una a una).</summary>
public sealed class TrainingPlayerDto
{
    public Guid TrainingSessionId { get; set; }
    public DateTime Date { get; set; }
    public string DayOfWeek { get; set; } = string.Empty;
    /// <summary>ES: Hora programada "HH:mm" y posición entre las sesiones de ese día.</summary>
    public string? ScheduledTime { get; set; }
    public int DayIndex { get; set; } = 1;
    public int DayCount { get; set; } = 1;
    public string MacrocycleName { get; set; } = string.Empty;
    public int MicrocycleNumber { get; set; }
    public string MicrocycleType { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int PlannedDuration { get; set; }

    /// <summary>ES: Segundos desde que el atleta inició la sesión (calculado en el servidor).</summary>
    public int ElapsedSeconds { get; set; }
    public int TotalThrows { get; set; }
    public List<TrainingPlayerPartDto> Parts { get; set; } = new();

    /// <summary>ES: La sesión es de hoy (solo se pueden iniciar las sesiones del día).</summary>
    public bool IsToday { get; set; }

    /// <summary>ES: Segundos desde la última tanda registrada (o el inicio): base del control de ritmo.</summary>
    public int SinceLastMarkSeconds { get; set; }

    /// <summary>ES: Reglas del equipo: ubicación, fotos obligatorias y ritmo según el VPM.</summary>
    public TrainingRulesDto Rules { get; set; } = new();

    /// <summary>ES: Fotos de evidencia (posición 1-4 y ruta).</summary>
    public List<TrainingPhotoDto> Photos { get; set; } = new();
    public TrainingFeedbackDto? Feedback { get; set; }

    /// <summary>ES: Fatiga percibida (RPE 0-10) que reportó al iniciar.</summary>
    public int? StartFatigueRpe { get; set; }
    public int? StartWellbeing { get; set; }

    /// <summary>ES: En pausa (el cronómetro no corre) y segundos en pausa acumulados.</summary>
    public bool IsPaused { get; set; }
    public int PausedSeconds { get; set; }

    /// <summary>ES: Bloque que se viene quedando atrás en la semana (va primero si el atleta no eligió otro orden).</summary>
    public LaggingBlockDto? Lagging { get; set; }

    /// <summary>ES: Pedir también fatiga y bienestar del auxiliar (equipos con BC3).</summary>
    public bool AskAssistant { get; set; }
}

public sealed class LaggingBlockDto
{
    public Guid SessionPartId { get; set; }
    public string Name { get; set; } = string.Empty;
    /// <summary>ES: Cumplimiento del componente en la semana (0-100) y cuántas sesiones quedó incompleto.</summary>
    public double WeekPercent { get; set; }
    public int IncompleteSessions { get; set; }
}

/// <summary>ES: Planificado vs. ejecutado de un bloque.</summary>
public sealed class TrainingBlockResultDto
{
    public string Name { get; set; } = string.Empty;
    public int ThrowsPlanned { get; set; }
    public int ThrowsDone { get; set; }
    public int Hits { get; set; }
    public int HitsThrows { get; set; }
    /// <summary>ES: Tandas con meta y cuántas la cumplieron.</summary>
    public int GoalSets { get; set; }
    public int GoalSetsMet { get; set; }
}

public sealed class TrainingPhotoDto
{
    public int Slot { get; set; }
    public string Url { get; set; } = string.Empty;
}

public sealed class TrainingPlayerPartDto
{
    public Guid SessionPartId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Order { get; set; }
    public List<TrainingPlayerSectionDto> Sections { get; set; } = new();

    /// <summary>ES: Segundos que tomó el bloque (suma de sus tandas registradas).</summary>
    public int DurationSeconds { get; set; }

    /// <summary>ES: RPE (0-10) al terminar el bloque.</summary>
    public int? Rpe { get; set; }

    /// <summary>ES: Foto de evidencia del bloque.</summary>
    public string? PhotoUrl { get; set; }
    /// <summary>ES: Cómo le salió el bloque según el atleta (1-5).</summary>
    public int? Score { get; set; }
}

public sealed class TrainingPlayerSectionDto
{
    /// <summary>ES: Bloque teórico: cuestionario a responder (null en tandas prácticas).</summary>
    public Guid? QuizPartId { get; set; }
    public string? QuizTitle { get; set; }

    /// <summary>ES: null = sin responder; submitted | pending_review | graded.</summary>
    public string? QuizStatus { get; set; }
    public double? QuizPercent { get; set; }

    public Guid SessionSectionId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Throws { get; set; }
    public bool OwnDiagonal { get; set; }
    public string? Observation { get; set; }

    /// <summary>ES: individual | pares | equipos</summary>
    public string? Modality { get; set; }
    public int? Box { get; set; }
    /// <summary>ES: roja | azul</summary>
    public string? BallColor { get; set; }
    /// <summary>ES: corta | media | larga</summary>
    public string? Distance { get; set; }
    /// <summary>ES: % con la mano derecha; el resto con la izquierda.</summary>
    public int? RightHandPercent { get; set; }

    /// <summary>ES: Distancia de trabajo en metros (0,5 a 12,5), además de corta/media/larga.</summary>
    public double? Meters { get; set; }

    /// <summary>ES: pendiente | terminada | no_realizada</summary>
    public string Status { get; set; } = "pendiente";

    /// <summary>ES: Aciertos reportados por el atleta.</summary>
    public int? Hits { get; set; }

    /// <summary>ES: Tiempo de ejecución registrado automáticamente.</summary>
    public DateTime? StartedAt { get; set; }
    public DateTime? EndedAt { get; set; }
    public int? DurationSeconds { get; set; }

    /// <summary>ES: Tiempo mínimo (s) para la tanda según el tiempo por bola del atleta (0 = sin límite).</summary>
    public int MinSeconds { get; set; }

    /// <summary>ES: Tanda dentro del ejercicio: "Tanda 3 de 5" (null en sesiones anteriores a las tandas).</summary>
    public Guid? SetGroupId { get; set; }
    public int? SetIndex { get; set; }
    public int? SetCount { get; set; }

    /// <summary>ES: Bola blanca en cm (X 0–600, Y desde la línea de lanzamiento).</summary>
    public int? JackX { get; set; }
    public int? JackY { get; set; }

    /// <summary>ES: Jugada del entrenador para la animación (JSON); null = la genérica.</summary>
    public string? PlayJson { get; set; }

    /// <summary>ES: Meta: "volumen" o "aciertos"; aciertos mínimos, aciertos pedidos y tope.</summary>
    public string? GoalMode { get; set; }
    public int? MinHits { get; set; }
    public int? TargetHits { get; set; }
    public int? PlannedThrows { get; set; }
}

public sealed class TrainingSectionResultDto
{
    /// <summary>ES: true = la hizo, false = no la hizo, null = volver a pendiente (deshacer).</summary>
    public bool? Done { get; set; }

    /// <summary>ES: Aciertos de la tanda (solo si la hizo).</summary>
    public int? Hits { get; set; }

    /// <summary>ES: Modo solo aciertos: lanzamientos que usó para lograrlos (hasta el tope).</summary>
    public int? ThrowsUsed { get; set; }
}

public sealed class TrainingFinishResultDto
{
    public int DurationSeconds { get; set; }
    public int SectionsDone { get; set; }
    public int SectionsSkipped { get; set; }
    public int ThrowsDone { get; set; }
    public int ThrowsPlanned { get; set; }
    public int XpEarned { get; set; }
    public TrainingStreakDto Streak { get; set; } = new();

    /// <summary>ES: Aciertos sobre los lanzamientos de las tandas con dato.</summary>
    public int Hits { get; set; }
    public int HitsThrows { get; set; }
    public double? Effectiveness { get; set; }

    /// <summary>ES: Segundos en pausa (no cuentan en la duración).</summary>
    public int PausedSeconds { get; set; }
    public List<TrainingBlockResultDto> Blocks { get; set; } = new();
}
