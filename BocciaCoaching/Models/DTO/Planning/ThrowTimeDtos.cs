namespace BocciaCoaching.Models.DTO.Planning;

// ════════════════════════════════════════════════════════════════════
// PRUEBA DE TIEMPO (10 BOLAS) Y CÁLCULO DEL VPM
// ════════════════════════════════════════════════════════════════════

/// <summary>ES: Tiempos de un lanzamiento de la prueba, en segundos.</summary>
public sealed class ThrowTimeDto
{
    /// <summary>ES: Lo que tarda en acomodarse en el box.</summary>
    public double Setup { get; set; }

    /// <summary>ES: Lo que tarda en hacer el gesto (el lanzamiento).</summary>
    public double Gesture { get; set; }

    /// <summary>ES: Lo que tarda en recoger la bola.</summary>
    public double Collect { get; set; }

    public double Total => Math.Round(Setup + Gesture + Collect, 2);
}

public sealed class SaveThrowTimeTestDto
{
    /// <summary>ES: Los 10 lanzamientos cronometrados (mínimo 3, máximo 20).</summary>
    public List<ThrowTimeDto> Throws { get; set; } = new();
    public string? Notes { get; set; }

    /// <summary>ES: true = actualizar el VPM base del atleta con el resultado.</summary>
    public bool ApplyToVpm { get; set; } = true;
}

/// <summary>ES: Sesión de referencia del atleta: duración y minutos de los componentes que no son lanzamientos.</summary>
public sealed class SessionReferenceDto
{
    public int SessionMinutes { get; set; }
    public int PhysicalMinutes { get; set; }
    public int TheoryMinutes { get; set; }
    public int PsychologyMinutes { get; set; }

    /// <summary>ES: true = recalcular el VPM base con el tiempo por bola vigente.</summary>
    public bool ApplyToVpm { get; set; } = true;
}

public sealed class ThrowTimeTestDto
{
    public Guid TestId { get; set; }
    public DateTime TestDate { get; set; }
    public List<ThrowTimeDto> Throws { get; set; } = new();
    public double SetupAverage { get; set; }
    public double GestureAverage { get; set; }
    public double CollectAverage { get; set; }
    public double SecondsPerBall { get; set; }
    public string? Notes { get; set; }
}

/// <summary>ES: Todo lo del cálculo del VPM de un atleta.</summary>
public sealed class AthleteThrowTimeDto
{
    public Guid AthleteId { get; set; }
    public string AthleteName { get; set; } = string.Empty;
    public string? Category { get; set; }

    /// <summary>ES: Tiempo por bola vigente (el de la última prueba).</summary>
    public double? SecondsPerBall { get; set; }

    public int SessionMinutes { get; set; }
    public int PhysicalMinutes { get; set; }
    public int TheoryMinutes { get; set; }
    public int PsychologyMinutes { get; set; }

    /// <summary>ES: Minutos que quedan para lanzar: sesión − (física general + teórica + psicológica).</summary>
    public int ThrowMinutes { get; set; }

    /// <summary>ES: VPM calculado = minutos de lanzamiento × 60 ÷ segundos por bola (null sin prueba).</summary>
    public int? CalculatedVpm { get; set; }

    /// <summary>ES: VPM base que usa hoy la planificación.</summary>
    public AthleteVpmDto Vpm { get; set; } = new();

    public ThrowTimeTestDto? LastTest { get; set; }
    public List<ThrowTimeTestDto> History { get; set; } = new();
}
