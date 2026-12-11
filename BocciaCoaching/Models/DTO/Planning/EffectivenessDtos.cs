namespace BocciaCoaching.Models.DTO.Planning;

/// <summary>
/// ES: Efectividad actual del atleta por componente técnico, para mostrarla al entrenador
/// mientras programa los ejercicios (por ejemplo "Control de fuerza 50 %").
/// </summary>
public sealed class AthleteEffectivenessDto
{
    public Guid AthleteId { get; set; }
    public string AthleteName { get; set; } = string.Empty;

    /// <summary>ES: Última evaluación de control de fuerza (null si no tiene).</summary>
    public EffectivenessAreaDto? Strength { get; set; }

    /// <summary>ES: Última evaluación de control de dirección (null si no tiene).</summary>
    public EffectivenessAreaDto? Direction { get; set; }

    /// <summary>ES: Última evaluación SAREMAS+ (null si no tiene).</summary>
    public EffectivenessAreaDto? Saremas { get; set; }

    /// <summary>ES: Efectividad de cada ejercicio del catálogo, por componente y código.</summary>
    public List<CodeEffectivenessDto> Codes { get; set; } = new();
}

public sealed class EffectivenessAreaDto
{
    public string Name { get; set; } = string.Empty;

    /// <summary>ES: Efectividad de la última evaluación (0-100).</summary>
    public double Percent { get; set; }

    /// <summary>ES: Diferencia con la evaluación anterior, en puntos (null si es la primera).</summary>
    public double? Change { get; set; }

    public double? Short { get; set; }
    public double? Medium { get; set; }
    public double? Long { get; set; }

    public DateTime LastDate { get; set; }
    public int Evaluations { get; set; }
}

public sealed class CodeEffectivenessDto
{
    /// <summary>ES: propulsion | saremas | 2x1 | escenarios</summary>
    public string ComponentKey { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    /// <summary>ES: Efectividad 0-100 (null = sin evaluación que lo mida).</summary>
    public double? Percent { get; set; }

    /// <summary>ES: De dónde sale el dato, p. ej. "Evaluación de control de fuerza".</summary>
    public string Source { get; set; } = string.Empty;

    /// <summary>ES: Gestos de SAREMAS+ que se promediaron, con su efectividad.</summary>
    public List<EffectivenessItemDto> Items { get; set; } = new();

    public double? Short { get; set; }
    public double? Medium { get; set; }
    public double? Long { get; set; }
    public double? Change { get; set; }
    public DateTime? LastDate { get; set; }
    public string? Note { get; set; }
}

public sealed class EffectivenessItemDto
{
    public string Name { get; set; } = string.Empty;
    public double Percent { get; set; }
    public int Throws { get; set; }
}

/// <summary>
/// ES: Rendimiento del atleta por distancia (cada 0,5 m), según sus últimas evaluaciones de
/// control de fuerza y de dirección. Sirve para sortear la blanca donde rinde menos.
/// </summary>
public sealed class DistanceProfileDto
{
    public Guid AthleteId { get; set; }

    /// <summary>ES: Evaluaciones usadas (fuerza + dirección).</summary>
    public int Evaluations { get; set; }
    public DateTime? LastDate { get; set; }
    public List<DistancePointDto> Points { get; set; } = new();

    /// <summary>ES: Distancias (m) con menor rendimiento, de la peor a la mejor (máx. 3).</summary>
    public List<double> Weakest { get; set; } = new();
}

public sealed class DistancePointDto
{
    /// <summary>ES: Distancia objetivo en metros (pasos de 0,5).</summary>
    public double Meters { get; set; }
    public int Throws { get; set; }

    /// <summary>ES: Puntos obtenidos sobre el máximo (0-100).</summary>
    public double Percent { get; set; }

    /// <summary>ES: Lanzamientos efectivos (puntaje ≥ 3) sobre el total (0-100).</summary>
    public double HitPercent { get; set; }
}
