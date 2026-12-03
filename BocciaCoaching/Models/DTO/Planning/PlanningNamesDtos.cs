namespace BocciaCoaching.Models.DTO.Planning;

/// <summary>ES: Nombres de los tipos base de microciclo y de mesociclo.</summary>
public sealed class PlanningNamesDto
{
    public List<PlanningTypeNameDto> Microcycles { get; set; } = new();
    public List<PlanningTypeNameDto> Mesocycles { get; set; } = new();
}

public sealed class PlanningTypeNameDto
{
    /// <summary>ES: Clave fija del tipo (ordinario, choque, acumulacion…).</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>ES: Nombre vigente.</summary>
    public string Name { get; set; } = string.Empty;
    public string DefaultName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string DefaultDescription { get; set; } = string.Empty;
    public bool IsCustom { get; set; }

    /// <summary>ES: Solo mesociclos: planificación a la que pertenece (bloques | clasica).</summary>
    public string? Model { get; set; }
}

public sealed class SavePlanningNamesDto
{
    public List<PlanningTypeNameItemDto> Items { get; set; } = new();

    /// <summary>ES: Renombrar también los mesociclos ya creados ("Meso 2 – Acumulación" → "Meso 2 – Nuevo nombre").</summary>
    public bool ApplyToExisting { get; set; } = true;
}

public sealed class PlanningTypeNameItemDto
{
    /// <summary>ES: micro | meso</summary>
    public string Kind { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;

    /// <summary>ES: Vacío o igual al original = volver al original.</summary>
    public string? Name { get; set; }
    public string? Description { get; set; }
}

public sealed class SavePlanningNamesResultDto
{
    public PlanningNamesDto Names { get; set; } = new();
    public int Changed { get; set; }
    public int MesocyclesRenamed { get; set; }
}
