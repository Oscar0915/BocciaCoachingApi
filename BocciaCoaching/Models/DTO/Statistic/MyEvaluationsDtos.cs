namespace BocciaCoaching.Models.DTO.Statistic;

/// <summary>ES: Evaluaciones terminadas de un atleta, con sus resultados (vista del atleta).</summary>
public sealed class MyEvaluationsDto
{
    public Guid AthleteId { get; set; }
    public string AthleteName { get; set; } = string.Empty;
    public List<MyStrengthResultDto> Strength { get; set; } = new();
    public List<MyDirectionResultDto> Direction { get; set; } = new();
    public List<MySaremasResultDto> Saremas { get; set; } = new();

    /// <summary>ES: Promedio por componente técnico SAREMAS+ (0-5) en todas sus evaluaciones.</summary>
    public List<MySaremasComponentDto> SaremasComponents { get; set; } = new();
}

public class MyEvaluationBaseDto
{
    public Guid EvaluationId { get; set; }
    public DateTime EvaluationDate { get; set; }
    public string Description { get; set; } = string.Empty;
    public string CoachName { get; set; } = string.Empty;

    /// <summary>ES: una | ambas (null = una mano, evaluaciones anteriores).</summary>
    public string? HandMode { get; set; }

    /// <summary>ES: derecha | izquierda (con una mano).</summary>
    public string? Hand { get; set; }

    /// <summary>ES: Resultado con cada mano (con ambas manos trae derecha e izquierda).</summary>
    public List<HandResultDto> Hands { get; set; } = new();
}

public sealed class MyStrengthResultDto : MyEvaluationBaseDto
{
    public double Effectiveness { get; set; }
    public double Accuracy { get; set; }
    public int EffectiveThrows { get; set; }
    public int FailedThrows { get; set; }
    public double ShortEffectiveness { get; set; }
    public double MediumEffectiveness { get; set; }
    public double LongEffectiveness { get; set; }
    public double ShortAccuracy { get; set; }
    public double MediumAccuracy { get; set; }
    public double LongAccuracy { get; set; }
}

public sealed class MyDirectionResultDto : MyEvaluationBaseDto
{
    public double Effectiveness { get; set; }
    public double Accuracy { get; set; }
    public int EffectiveThrows { get; set; }
    public int FailedThrows { get; set; }
    public double ShortEffectiveness { get; set; }
    public double MediumEffectiveness { get; set; }
    public double LongEffectiveness { get; set; }
    public double DeviatedLeftPercentage { get; set; }
    public double DeviatedRightPercentage { get; set; }
}

public sealed class MySaremasResultDto : MyEvaluationBaseDto
{
    /// <summary>ES: Suma de puntos del atleta (28 lanzamientos x 5 = 140).</summary>
    public int TotalScore { get; set; }
    public int Throws { get; set; }
    /// <summary>ES: Promedio por lanzamiento (0-5).</summary>
    public double AverageScore { get; set; }
    public int MaxScore { get; set; }
}

public sealed class MySaremasComponentDto
{
    public string Component { get; set; } = string.Empty;
    public double Average { get; set; }
    public int Throws { get; set; }
}
