namespace BocciaCoaching.Models.DTO.Session;

/// <summary>ES: Intensidad que el entrenador espera de una sesión programada (RPE 0-10). Null la borra.</summary>
public sealed class PlannedRpeDto
{
    public int? Rpe { get; set; }
}

/// <summary>
/// ES: Calibración de la intensidad: lo que el entrenador esperaba de cada sesión (RPE planificado) frente
/// al RPE que reportó el atleta al terminarla. Sirve para detectar si el entrenador subestima o sobreestima
/// la carga, o si el atleta "comprime" su percepción hacia la media (baja → la siente alta; alta → no tanto).
/// </summary>
public sealed class IntensityCalibrationDto
{
    /// <summary>ES: "athlete" o "team".</summary>
    public string Scope { get; set; } = "athlete";
    public Guid? AthleteId { get; set; }
    public Guid? TeamId { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTime From { get; set; }
    public DateTime To { get; set; }

    /// <summary>ES: Sesiones con intensidad esperada y RPE del atleta.</summary>
    public int Pairs { get; set; }
    /// <summary>ES: Sesiones terminadas con RPE del atleta pero sin intensidad esperada.</summary>
    public int MissingPlanned { get; set; }

    public double? MeanPlanned { get; set; }
    public double? MeanAthlete { get; set; }
    /// <summary>ES: Promedio de (atleta − entrenador). Positivo: el atleta la siente más dura.</summary>
    public double? Bias { get; set; }
    /// <summary>ES: Error absoluto medio.</summary>
    public double? Mae { get; set; }
    /// <summary>ES: % de sesiones en que difieren a lo sumo 1 punto.</summary>
    public double? Agreement { get; set; }
    /// <summary>ES: Correlación de Pearson entre lo esperado y lo percibido.</summary>
    public double? Correlation { get; set; }
    /// <summary>ES: Recta atleta = Intercept + Slope × entrenador. Pendiente &lt; 1: percepción comprimida hacia la media.</summary>
    public double? Slope { get; set; }
    public double? Intercept { get; set; }

    /// <summary>ES: insuficiente | calibrado | compresion | subestima | sobreestima | variable</summary>
    public string Pattern { get; set; } = "insuficiente";

    public List<IntensityZoneDto> Zones { get; set; } = new();
    public List<IntensityPointDto> Points { get; set; } = new();
    /// <summary>ES: Solo para el equipo: calibración por atleta.</summary>
    public List<AthleteCalibrationDto> Athletes { get; set; } = new();
    /// <summary>ES: RPE que probablemente reportará el atleta para cada intensidad esperada (0-10), con 5 o más pares.</summary>
    public List<ExpectedRpeDto> Expected { get; set; } = new();
}

public sealed class IntensityZoneDto
{
    /// <summary>ES: baja (0-3) | media (4-6) | alta (7-10)</summary>
    public string Zone { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public int Sessions { get; set; }
    public double? CoachAvg { get; set; }
    public double? AthleteAvg { get; set; }
    public double? Gap { get; set; }
    /// <summary>ES: % en que el atleta la sintió más dura (más de 1 punto por encima).</summary>
    public double? HarderPct { get; set; }
    /// <summary>ES: % en que el atleta la sintió más suave (más de 1 punto por debajo).</summary>
    public double? EasierPct { get; set; }
}

public sealed class IntensityPointDto
{
    public Guid TrainingSessionId { get; set; }
    public DateTime Date { get; set; }
    public Guid AthleteId { get; set; }
    public string AthleteName { get; set; } = string.Empty;
    public int Planned { get; set; }
    public int Athlete { get; set; }
    /// <summary>ES: Promedio del RPE que reportó al cerrar cada bloque.</summary>
    public double? BlocksAvg { get; set; }
}

public sealed class AthleteCalibrationDto
{
    public Guid AthleteId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Image { get; set; }
    public int Pairs { get; set; }
    public double? Bias { get; set; }
    public double? Mae { get; set; }
    public double? Agreement { get; set; }
    public double? Slope { get; set; }
    public string Pattern { get; set; } = "insuficiente";
}

public sealed class ExpectedRpeDto
{
    public int Planned { get; set; }
    public double Athlete { get; set; }
}
