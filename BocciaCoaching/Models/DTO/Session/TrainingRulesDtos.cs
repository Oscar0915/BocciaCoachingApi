namespace BocciaCoaching.Models.DTO.Session;

/// <summary>ES: Reglas del equipo para las sesiones de entrenamiento.</summary>
public sealed class TeamTrainingSettingsDto
{
    public Guid TeamId { get; set; }
    public bool RequireLocation { get; set; }
    public string? VenueName { get; set; }
    public double? VenueLatitude { get; set; }
    public double? VenueLongitude { get; set; }
    public int VenueRadiusMeters { get; set; } = 150;
    public bool RequirePhotos { get; set; }
    public int MinPhotos { get; set; } = 1;
    public bool EnforcePace { get; set; } = true;
    /// <summary>ES: Lanzamientos por tanda por defecto (null o 0 = sin dividir).</summary>
    public int? ThrowsPerSet { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

/// <summary>ES: Ubicación del atleta al iniciar la sesión.</summary>
public sealed class StartTrainingDto
{
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }

    /// <summary>ES: Precisión del GPS en metros.</summary>
    public double? Accuracy { get; set; }

    /// <summary>ES: Fatiga percibida al iniciar (RPE de fatiga 0-10).</summary>
    public int? FatigueRpe { get; set; }
}

/// <summary>ES: RPE del atleta al terminar un bloque.</summary>
public sealed class PartRpeDto
{
    /// <summary>ES: 0 (nada) a 10 (máximo).</summary>
    public int Rpe { get; set; }

    /// <summary>ES: Opcional: cómo le salió el bloque, 1 (mal) a 5 (excelente).</summary>
    public int? Score { get; set; }
}

/// <summary>ES: Retroalimentación del atleta al terminar la sesión.</summary>
public sealed class FinishTrainingDto
{
    /// <summary>ES: Esfuerzo percibido (RPE) de 1 a 10.</summary>
    public int? Rpe { get; set; }

    /// <summary>ES: Cómo se sintió: 1 (mal) a 5 (excelente).</summary>
    public int? Satisfaction { get; set; }
    public string? Comment { get; set; }
}

/// <summary>ES: Reglas que aplican a la sesión del atleta (las del equipo + su tiempo por bola).</summary>
public sealed class TrainingRulesDto
{
    public bool RequireLocation { get; set; }
    public string? VenueName { get; set; }
    public int VenueRadiusMeters { get; set; }
    public bool RequirePhotos { get; set; }
    public int MinPhotos { get; set; }
    public bool EnforcePace { get; set; }

    /// <summary>ES: Segundos por bola del atleta (prueba de 10 bolas); null = sin prueba.</summary>
    public double? SecondsPerBall { get; set; }
}

public sealed class TrainingFeedbackDto
{
    /// <summary>ES: Fatiga percibida al iniciar.</summary>
    public int? StartFatigueRpe { get; set; }
    public int? Rpe { get; set; }
    public int? Satisfaction { get; set; }
    public string? Comment { get; set; }
    public DateTime? At { get; set; }
}

/// <summary>ES: Crear o renombrar un bloque (componente) de la sesión.</summary>
public sealed class SaveSessionBlockDto
{
    public string Name { get; set; } = string.Empty;
    public int? Order { get; set; }
}
