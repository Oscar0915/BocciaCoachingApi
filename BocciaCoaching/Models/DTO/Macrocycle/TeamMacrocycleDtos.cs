namespace BocciaCoaching.Models.DTO.Macrocycle;

/// <summary>ES: Macrociclo general del equipo (calendario con los atletas de cada evento).</summary>
public sealed class TeamMacrocycleDto
{
    public Guid TeamMacrocycleId { get; set; }
    public Guid TeamId { get; set; }
    public Guid CoachId { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string? Notes { get; set; }
    public string? PlanningModel { get; set; }
    public DateTime? GeneratedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public List<TeamMacrocycleAthleteDto> Athletes { get; set; } = new();
    public List<TeamMacrocycleEventDto> Events { get; set; } = new();
}

public sealed class TeamMacrocycleAthleteDto
{
    public Guid AthleteId { get; set; }
    public string AthleteName { get; set; } = string.Empty;
    public string? Category { get; set; }
    public string? Photo { get; set; }

    /// <summary>ES: Macrociclo individual generado (null si aún no se genera).</summary>
    public Guid? MacrocycleId { get; set; }
    public DateTime? SyncedAt { get; set; }

    /// <summary>ES: Eventos del calendario general a los que va.</summary>
    public int EventCount { get; set; }
}

public sealed class TeamMacrocycleEventDto
{
    /// <summary>ES: Vacío al crear un evento nuevo.</summary>
    public Guid? TeamMacrocycleEventId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = "competencia";

    /// <summary>ES: local | regional | nacional | internacional</summary>
    public string? Level { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string? Location { get; set; }
    /// <summary>ES: Ciudad o región del catálogo geográfico (municipio (DIVIPOLA/IBGE), ISO 3166-2 o país).</summary>
    public string? PlaceCode { get; set; }
    public string? Notes { get; set; }

    /// <summary>ES: Atletas que van. Vacío = todos los del macrociclo general.</summary>
    public List<Guid> AthleteIds { get; set; } = new();
}

/// <summary>ES: Crear o reemplazar el macrociclo general completo.</summary>
public sealed class SaveTeamMacrocycleDto
{
    public Guid TeamId { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string? Notes { get; set; }
    public string? PlanningModel { get; set; }
    public List<Guid> AthleteIds { get; set; } = new();
    public List<TeamMacrocycleEventDto> Events { get; set; } = new();
}

public sealed class TeamMacrocycleSummaryDto
{
    public Guid TeamMacrocycleId { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public int AthleteCount { get; set; }
    public int EventCount { get; set; }
    public int GeneratedCount { get; set; }
    public DateTime? GeneratedAt { get; set; }
}

/// <summary>ES: Resultado de generar / sincronizar los macrociclos individuales.</summary>
public sealed class TeamMacrocycleGenerateResultDto
{
    public int Created { get; set; }
    public int Updated { get; set; }
    public int Skipped { get; set; }
    public List<TeamMacrocycleGenerateItemDto> Items { get; set; } = new();
}

public sealed class TeamMacrocycleGenerateItemDto
{
    public Guid AthleteId { get; set; }
    public string AthleteName { get; set; } = string.Empty;
    public Guid? MacrocycleId { get; set; }

    /// <summary>ES: creado | actualizado | sin_cambios | omitido</summary>
    public string Action { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}
