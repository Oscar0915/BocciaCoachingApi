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
}

/// <summary>ES: Sesión lista para el modo entrenamiento (tarjetas una a una).</summary>
public sealed class TrainingPlayerDto
{
    public Guid TrainingSessionId { get; set; }
    public DateTime Date { get; set; }
    public string DayOfWeek { get; set; } = string.Empty;
    public string MacrocycleName { get; set; } = string.Empty;
    public int MicrocycleNumber { get; set; }
    public string MicrocycleType { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int PlannedDuration { get; set; }

    /// <summary>ES: Segundos desde que el atleta inició la sesión (calculado en el servidor).</summary>
    public int ElapsedSeconds { get; set; }
    public int TotalThrows { get; set; }
    public List<TrainingPlayerPartDto> Parts { get; set; } = new();
}

public sealed class TrainingPlayerPartDto
{
    public Guid SessionPartId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Order { get; set; }
    public List<TrainingPlayerSectionDto> Sections { get; set; } = new();
}

public sealed class TrainingPlayerSectionDto
{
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

    /// <summary>ES: pendiente | terminada | no_realizada</summary>
    public string Status { get; set; } = "pendiente";
}

public sealed class TrainingSectionResultDto
{
    /// <summary>ES: true = la hizo, false = no la hizo, null = volver a pendiente (deshacer).</summary>
    public bool? Done { get; set; }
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
}
