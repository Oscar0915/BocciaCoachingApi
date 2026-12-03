namespace BocciaCoaching.Models.DTO.Statistic;

/// <summary>ES: Resultados por mano de una evaluación (fuerza, dirección o SAREMAS+).</summary>
public sealed class EvaluationHandsDto
{
    public Guid EvaluationId { get; set; }

    /// <summary>ES: fuerza | direccion | saremas</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>ES: una | ambas (null = una mano, evaluaciones anteriores).</summary>
    public string? HandMode { get; set; }

    /// <summary>ES: derecha | izquierda (con una mano).</summary>
    public string? Hand { get; set; }

    /// <summary>ES: "Ambas manos", "Mano derecha"…</summary>
    public string HandLabel { get; set; } = string.Empty;

    public List<AthleteHandsDto> Athletes { get; set; } = new();
}

public sealed class AthleteHandsDto
{
    public Guid AthleteId { get; set; }
    public string AthleteName { get; set; } = string.Empty;
    public List<HandResultDto> Hands { get; set; } = new();
}

public sealed class HandResultDto
{
    /// <summary>ES: derecha | izquierda</summary>
    public string Hand { get; set; } = string.Empty;
    public int Throws { get; set; }

    /// <summary>ES: Puntos sobre el máximo (0-100).</summary>
    public double Effectiveness { get; set; }

    /// <summary>ES: Lanzamientos efectivos (puntaje ≥ 3) sobre el total (0-100).</summary>
    public double Accuracy { get; set; }
    public double AverageScore { get; set; }

    /// <summary>ES: Solo fuerza y dirección.</summary>
    public double? ShortEffectiveness { get; set; }
    public double? MediumEffectiveness { get; set; }
    public double? LongEffectiveness { get; set; }
}
