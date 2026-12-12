namespace BocciaCoaching.Models.DTO.Team;

/// <summary>ES: Todo lo que muestra el inicio del entrenador para un equipo, en una sola respuesta.</summary>
public sealed class TeamHomeDto
{
    public Guid TeamId { get; set; }
    public string TeamName { get; set; } = string.Empty;
    public string? Country { get; set; }
    public DateTime Today { get; set; }
    public DateTime GeneratedAt { get; set; }

    public TeamHomeAthletesDto Athletes { get; set; } = new();
    public TeamHomeWellnessDto Wellness { get; set; } = new();
    public TeamHomeEvaluationsDto Evaluations { get; set; } = new();
    public TeamHomePerformanceDto Performance { get; set; } = new();
    public TeamHomePlanningDto Planning { get; set; } = new();
    public TeamHomeSessionsDto Sessions { get; set; } = new();
}

public sealed class TeamHomeAthletesDto
{
    public int Total { get; set; }
    public List<TeamHomeCountDto> ByCategory { get; set; } = new();
}

public sealed class TeamHomeCountDto
{
    public string Label { get; set; } = string.Empty;
    public int Count { get; set; }
}

public sealed class TeamHomeWellnessDto
{
    /// <summary>ES: false si no se pudo consultar (p. ej. sin permisos de entrenador sobre el equipo).</summary>
    public bool Available { get; set; }
    public int Total { get; set; }
    public int Completed { get; set; }
    public int Pending { get; set; }
    public int Green { get; set; }
    public int Yellow { get; set; }
    public int Red { get; set; }
    public double? AverageScore { get; set; }

    /// <summary>ES: Atletas en rojo o amarillo hoy (los rojos primero).</summary>
    public List<TeamHomeWellnessAlertDto> Alerts { get; set; } = new();
    public List<TeamHomeAthleteRefDto> PendingAthletes { get; set; } = new();
}

public sealed class TeamHomeWellnessAlertDto
{
    public Guid AthleteId { get; set; }
    public string AthleteName { get; set; } = string.Empty;
    public string ReadinessLevel { get; set; } = string.Empty;
    public int TotalScore { get; set; }
    public string? Observations { get; set; }
}

public sealed class TeamHomeAthleteRefDto
{
    public Guid AthleteId { get; set; }
    public string AthleteName { get; set; } = string.Empty;
}

public sealed class TeamHomeEvaluationsDto
{
    public int CompletedLast30Days { get; set; }
    public int CompletedPrevious30Days { get; set; }
    public int CompletedTotal { get; set; }
    public DateTime? LastEvaluationDate { get; set; }

    /// <summary>ES: Evaluaciones abiertas del equipo con su avance.</summary>
    public List<TeamHomeActiveEvaluationDto> Active { get; set; } = new();

    /// <summary>ES: Últimas evaluaciones terminadas (fuerza, dirección, SAREMAS+).</summary>
    public List<TeamHomeRecentEvaluationDto> Recent { get; set; } = new();
}

public sealed class TeamHomeActiveEvaluationDto
{
    public Guid EvaluationId { get; set; }
    /// <summary>ES: fuerza | direccion | saremas</summary>
    public string Kind { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime EvaluationDate { get; set; }
    public int Athletes { get; set; }
    public int ThrowsDone { get; set; }
    public int TotalThrows { get; set; }
}

public sealed class TeamHomeRecentEvaluationDto
{
    public Guid EvaluationId { get; set; }
    public string Kind { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime EvaluationDate { get; set; }
    public int Athletes { get; set; }
    /// <summary>ES: Promedio del equipo en esa evaluación (% de efectividad o % del máximo SAREMAS+).</summary>
    public double? Average { get; set; }
}

public sealed class TeamHomePerformanceDto
{
    /// <summary>ES: Promedio de la última evaluación de cada atleta (%).</summary>
    public double? StrengthAverage { get; set; }
    public double? DirectionAverage { get; set; }
    /// <summary>ES: SAREMAS+ como % del puntaje máximo.</summary>
    public double? SaremasAverage { get; set; }
    public List<TeamHomeAthletePerformanceDto> Athletes { get; set; } = new();
}

public sealed class TeamHomeAthletePerformanceDto
{
    public Guid AthleteId { get; set; }
    public string AthleteName { get; set; } = string.Empty;
    public string? Category { get; set; }
    public double? Strength { get; set; }
    public double? StrengthTrend { get; set; }
    public double? Direction { get; set; }
    public double? DirectionTrend { get; set; }
    public double? Saremas { get; set; }
    public double? SaremasTrend { get; set; }
    /// <summary>ES: Promedio de los tipos evaluados (%), para ordenar.</summary>
    public double? Overall { get; set; }
    public DateTime? LastEvaluationDate { get; set; }
}

public sealed class TeamHomePlanningDto
{
    public List<TeamHomeMacrocycleDto> ActiveMacrocycles { get; set; } = new();
    public List<TeamHomeEventDto> UpcomingEvents { get; set; } = new();
}

public sealed class TeamHomeMacrocycleDto
{
    public Guid MacrocycleId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string AthleteName { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public int CurrentWeek { get; set; }
    public int TotalWeeks { get; set; }
    public string? PeriodName { get; set; }
    public string? MesocycleName { get; set; }
    public string? MicrocycleType { get; set; }
}

public sealed class TeamHomeEventDto
{
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string? Location { get; set; }
    public int DaysLeft { get; set; }
    public List<string> Athletes { get; set; } = new();
}

public sealed class TeamHomeSessionsDto
{
    public int WeekPlanned { get; set; }
    public int WeekCompleted { get; set; }
    public int TodayPlanned { get; set; }
    public List<TeamHomeSessionDto> Today { get; set; } = new();
}

public sealed class TeamHomeSessionDto
{
    public Guid TrainingSessionId { get; set; }
    public Guid AthleteId { get; set; }
    public string AthleteName { get; set; } = string.Empty;
    public string MacrocycleName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int Duration { get; set; }
    public string? MicrocycleType { get; set; }
}
