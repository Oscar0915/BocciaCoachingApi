namespace BocciaCoaching.Models.DTO.Planning;

/// <summary>ES: Componentes técnicos y sus ejercicios con el nombre vigente y el original.</summary>
public sealed class TechnicalComponentDto
{
    public string Key { get; set; } = string.Empty;
    public string DefaultName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsCustom { get; set; }
    public List<TechnicalSectionDto> Sections { get; set; } = new();
}

public sealed class TechnicalSectionDto
{
    public string Code { get; set; } = string.Empty;
    public string DefaultName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsCustom { get; set; }
}

public sealed class SaveTechnicalCatalogDto
{
    /// <summary>ES: Nombres a guardar. Vacío o igual al original = vuelve al nombre original.</summary>
    public List<TechnicalNameItemDto> Items { get; set; } = new();

    /// <summary>ES: Renombrar también las sesiones programadas (no iniciadas) que ya existen.</summary>
    public bool ApplyToScheduledSessions { get; set; }
}

public sealed class TechnicalNameItemDto
{
    public string ComponentKey { get; set; } = string.Empty;

    /// <summary>ES: Código del ejercicio (p. ej. "Ap"); vacío para el nombre del componente.</summary>
    public string? Code { get; set; }
    public string? Name { get; set; }
}

public sealed class SaveTechnicalCatalogResultDto
{
    public List<TechnicalComponentDto> Catalog { get; set; } = new();
    public int Changed { get; set; }
    public int SessionPartsRenamed { get; set; }
    public int SessionSectionsRenamed { get; set; }
}
