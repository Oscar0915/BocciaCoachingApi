namespace BocciaCoaching.Models.DTO.Planning;

// ════════════════════════════════════════════════════════════════════
// PLANTILLAS DE MICROCICLO
// ════════════════════════════════════════════════════════════════════

/// <summary>ES: Plantilla de un tipo de microciclo (lunes a sábado). Porcentajes de 0.0 a 1.0.</summary>
public sealed class MicroTemplateDto
{
    /// <summary>ES: ordinario | choque | estabilizacion | intensidad | activacion | competitivo | recuperacion | descarga | evaluacion</summary>
    public string TypeKey { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsCustom { get; set; }
    public List<MicroTemplateDayDto> Days { get; set; } = new();

    /// <summary>ES: Ejercicios de cada componente con su peso relativo dentro del componente.</summary>
    public List<MicroTemplateComponentDto> Components { get; set; } = new();
}

public sealed class MicroTemplateDayDto
{
    /// <summary>ES: lunes | martes | miercoles | jueves | viernes | sabado</summary>
    public string Day { get; set; } = string.Empty;

    /// <summary>ES: % del VPM de ese día (0.5 = la mitad del VPM).</summary>
    public double Percent { get; set; }

    /// <summary>ES: true = trabajo en diagonal propia; false = con oponente a 3 m.</summary>
    public bool OwnDiagonal { get; set; }

    /// <summary>ES: % de los lanzamientos del día para cada componente (suman 1.0).</summary>
    public List<MicroShareDto> Components { get; set; } = new();
}

public sealed class MicroShareDto
{
    public string Key { get; set; } = string.Empty;
    public double Percent { get; set; }
}

public sealed class MicroTemplateComponentDto
{
    /// <summary>ES: propulsion | saremas | 2x1 | escenarios</summary>
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public List<MicroSectionWeightDto> Sections { get; set; } = new();
}

public sealed class MicroSectionWeightDto
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public double Weight { get; set; }
}

// ════════════════════════════════════════════════════════════════════
// VPM DEL ATLETA
// ════════════════════════════════════════════════════════════════════

public sealed class AthleteVpmDto
{
    public Guid AthleteId { get; set; }
    public string AthleteName { get; set; } = string.Empty;
    public string? Category { get; set; }
    public int BaseVpm { get; set; }

    /// <summary>ES: true si no se ha definido y se usa el sugerido por categoría.</summary>
    public bool IsSuggested { get; set; }
    public string Source { get; set; } = string.Empty;
    public DateTime? UpdatedAt { get; set; }

    /// <summary>ES: Segundos por bola de la última prueba de tiempo (null si no la tiene).</summary>
    public double? SecondsPerBall { get; set; }

    /// <summary>ES: Sesión de referencia (minutos) y minutos de física general, teórica y psicológica.</summary>
    public int? SessionMinutes { get; set; }
    public int? PhysicalMinutes { get; set; }
    public int? TheoryMinutes { get; set; }
    public int? PsychologyMinutes { get; set; }

    /// <summary>ES: Minutos que no son de lanzamientos (física general + teórica + psicológica).</summary>
    public int NonThrowMinutes { get; set; }
}

public sealed class SetAthleteVpmDto
{
    public int BaseVpm { get; set; }
}

// ════════════════════════════════════════════════════════════════════
// PLAN DE UN MICROCICLO
// ════════════════════════════════════════════════════════════════════

public sealed class MicroPlanDto
{
    public Guid MicrocycleId { get; set; }
    public Guid MacrocycleId { get; set; }
    public string MacrocycleName { get; set; } = string.Empty;
    public Guid AthleteId { get; set; }
    public string AthleteName { get; set; } = string.Empty;

    public MicroPlanContextDto Context { get; set; } = new();
    public MicroPlanVpmDto Vpm { get; set; } = new();

    public string TemplateKey { get; set; } = string.Empty;
    public string TemplateName { get; set; } = string.Empty;
    public bool TemplateIsCustom { get; set; }

    public List<MicroPlanDayDto> Days { get; set; } = new();
    public int WeekThrows { get; set; }

    /// <summary>ES: Sesiones que ya existen en la semana (para avisar antes de reemplazarlas).</summary>
    public List<MicroPlanExistingDto> Existing { get; set; } = new();

    /// <summary>ES: Cargas que el macrociclo planificó para esta semana y cómo se aplicaron.</summary>
    public MicroPlanMacroLoadDto? MacroLoad { get; set; }

    /// <summary>ES: Alertas por el estado de salud y las evaluaciones del atleta.</summary>
    public PlanningAlertsDto? Alerts { get; set; }

    /// <summary>ES: Lanzamientos por tanda por defecto del equipo (null = sin dividir).</summary>
    public int? DefaultThrowsPerSet { get; set; }

    /// <summary>ES: Sesión que se está editando (el día de esa sesión viene con su contenido actual).</summary>
    public Guid? EditingSessionId { get; set; }

    /// <summary>ES: Saldo de la semana: lanzamientos del 100 % (lo que el macro le da a la semana).
    /// Lo planificado no debería pasarse de este valor.</summary>
    public int WeekTarget { get; set; }

    /// <summary>ES: Avisos de la secuencia (p. ej. una sesión que no cabe por un festivo).</summary>
    public List<string> SequenceNotes { get; set; } = new();

    /// <summary>ES: Días con compromiso de la Selección (doble carga) y el estado de su autorización.</summary>
    public List<BocciaCoaching.Services.Planning.DoubleLoadDayDto> DoubleLoad { get; set; } = new();

    /// <summary>ES: Efectividad del atleta por código de ejercicio (últimos 120 días), para avisar
    /// si una meta queda por debajo de su promedio.</summary>
    public List<ExerciseAverageDto> ExerciseAverages { get; set; } = new();
}

public sealed class ExerciseAverageDto
{
    public string Code { get; set; } = string.Empty;
    /// <summary>ES: Aciertos / lanzamientos, de 0 a 1.</summary>
    public double Effectiveness { get; set; }
    public int Throws { get; set; }
}

/// <summary>
/// ES: Distribución del macrociclo para la semana (6 componentes) convertida a una sesión al 100 %:
/// minutos para física general, teórica y psicológica; lanzamientos para física específica (propulsión),
/// técnica (SAREMAS+) y táctica (2x1 y escenarios).
/// </summary>
public sealed class MicroPlanMacroLoadDto
{
    /// <summary>ES: true si el VPM y el reparto salen del macrociclo (hay prueba de tiempo).</summary>
    public bool Matches { get; set; }
    public int SessionMinutes { get; set; }
    public double? SecondsPerBall { get; set; }

    /// <summary>ES: Lanzamientos al 100 % según el macrociclo (null sin prueba de tiempo).</summary>
    public int? Throws { get; set; }

    /// <summary>ES: Minutos de física general, teórica y psicológica por sesión.</summary>
    public int NonThrowMinutes { get; set; }
    public string? Note { get; set; }
    public List<MicroPlanMacroItemDto> Items { get; set; } = new();
}

public sealed class MicroPlanMacroItemDto
{
    /// <summary>ES: fisicaGeneral | fisicaEspecial | tecnica | tactica | teorica | psicologica</summary>
    public string Key { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public double Percent { get; set; }
    public int? Minutes { get; set; }
    public int? Throws { get; set; }

    /// <summary>ES: Componentes de la sesión a los que corresponde (propulsion, saremas, 2x1, escenarios).</summary>
    public List<string> Components { get; set; } = new();
}

/// <summary>ES: En qué parte del macrociclo está la semana.</summary>
public sealed class MicroPlanContextDto
{
    public int WeekNumber { get; set; }
    public int TotalWeeks { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string MicrocycleType { get; set; } = string.Empty;
    public string? PeriodName { get; set; }
    public string? PeriodType { get; set; }
    public string? MesocycleName { get; set; }
    public string? MesocycleType { get; set; }
    public int WeekInMesocycle { get; set; }
    public int MesocycleWeeks { get; set; }
    public bool HasPeakPerformance { get; set; }

    /// <summary>ES: Enfoque de la semana según el mesociclo (p. ej. "Técnica de base").</summary>
    public string? Focus { get; set; }
    public List<string> Notes { get; set; } = new();
    public List<MicroPlanEventDto> Events { get; set; } = new();
}

public sealed class MicroPlanEventDto
{
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
}

public sealed class MicroPlanVpmDto
{
    public int Base { get; set; }
    public bool BaseIsSuggested { get; set; }
    public string BaseSource { get; set; } = string.Empty;
    public double StageFactor { get; set; }
    public string StageLabel { get; set; } = string.Empty;
    public double ProgressionFactor { get; set; }
    public int Final { get; set; }

    /// <summary>ES: true si el entrenador escribió el VPM de esta semana a mano.</summary>
    public bool IsOverride { get; set; }
}

public sealed class MicroPlanDayDto
{
    public string Day { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public DateTime Date { get; set; }
    public double Percent { get; set; }
    public int Throws { get; set; }
    public int Duration { get; set; }
    public bool OwnDiagonal { get; set; }

    /// <summary>ES: Día sin entrenamiento por un evento (competencia, descanso).</summary>
    public bool Blocked { get; set; }
    public string? Note { get; set; }
    /// <summary>ES: Número en la secuencia de la semana (Día 1, Día 2…); null si no hay sesión.</summary>
    public int? Sequence { get; set; }
    /// <summary>ES: Marca del día: festivo | partido_simulado | evaluacion.</summary>
    public string? Mark { get; set; }
    public string? MarkNote { get; set; }

    /// <summary>ES: Solo al editar una sesión: la intensidad y la hora que ya tiene.</summary>
    public int? PlannedRpe { get; set; }
    public string? ScheduledTime { get; set; }
    public List<MicroPlanComponentDto> Components { get; set; } = new();
}

public sealed class MicroPlanComponentDto
{
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public double Percent { get; set; }
    public int Throws { get; set; }
    public List<MicroPlanSectionDto> Sections { get; set; } = new();
}

public sealed class MicroPlanSectionDto
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Throws { get; set; }

    /// <summary>ES: Peso del ejercicio en la plantilla (para repartir si se cambia el volumen).</summary>
    public double Weight { get; set; }
    public bool OwnDiagonal { get; set; }

    /// <summary>ES: individual | pares | equipos</summary>
    public string? Modality { get; set; }
    /// <summary>ES: Cajón 1-6 (individual 3-4, pares 2-5, equipos 1-6).</summary>
    public int? Box { get; set; }
    /// <summary>ES: roja | azul</summary>
    public string? BallColor { get; set; }
    /// <summary>ES: corta | media | larga</summary>
    public string? Distance { get; set; }
    /// <summary>ES: % con la mano derecha (0-100); el resto con la izquierda.</summary>
    public int? RightHandPercent { get; set; }

    /// <summary>ES: Distancia de trabajo en metros (0,5 a 12,5), además de corta/media/larga.</summary>
    public double? Meters { get; set; }

    /// <summary>ES: Lanzamientos por tanda de este ejercicio. Null = el del equipo; 0 = sin dividir.</summary>
    public int? ThrowsPerSet { get; set; }

    /// <summary>ES: Bola blanca en cm (X a lo ancho 0–600, Y desde la línea de lanzamiento 0–1000).</summary>
    public int? JackX { get; set; }
    public int? JackY { get; set; }

    /// <summary>ES: Meta: "volumen" (por defecto) o "aciertos" (volumen abierto; Throws es el tope).</summary>
    public string? GoalMode { get; set; }
    /// <summary>ES: Aciertos mínimos por tanda (modo volumen).</summary>
    public int? MinHitsPerSet { get; set; }
    /// <summary>ES: Aciertos pedidos (modo solo aciertos).</summary>
    public int? TargetHits { get; set; }

    /// <summary>ES: Jugada animada (JSON), copiada del banco de ejercicios.</summary>
    public string? PlayJson { get; set; }
}

public sealed class MicroPlanExistingDto
{
    public Guid TrainingSessionId { get; set; }
    public string Day { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int Throws { get; set; }
    /// <summary>ES: Número de la sesión en la semana (Día N).</summary>
    public int? Sequence { get; set; }
}

/// <summary>ES: Plan (posiblemente editado) que se guarda como sesiones de entrenamiento.</summary>
public sealed class MicroPlanSaveDto
{
    public int Vpm { get; set; }

    /// <summary>ES: Reemplazar las sesiones programadas (no iniciadas) de esos días.</summary>
    public bool ReplaceExisting { get; set; }

    /// <summary>ES: Agregar la sesión aunque el día ya tenga otras (nueva sesión de un día).</summary>
    public bool Append { get; set; }

    /// <summary>ES: Editar esta sesión (aún programada) en lugar de crear una: se reescriben sus
    /// componentes y ejercicios con el día del plan que tenga su mismo día de la semana.</summary>
    public Guid? SessionId { get; set; }
    public List<MicroPlanSaveDayDto> Days { get; set; } = new();
}

public sealed class MicroPlanSaveDayDto
{
    public string Day { get; set; } = string.Empty;
    public double Percent { get; set; }
    public int Duration { get; set; }
    /// <summary>ES: Intensidad que el entrenador espera de la sesión (RPE 0-10).</summary>
    public int? PlannedRpe { get; set; }
    /// <summary>ES: Hora programada "HH:mm" (opcional; útil con varias sesiones el mismo día).</summary>
    public string? ScheduledTime { get; set; }
    /// <summary>ES: Número en la secuencia de la semana (Día 1, Día 2…).</summary>
    public int? Sequence { get; set; }
    public List<MicroPlanComponentDto> Components { get; set; } = new();
}

/// <summary>ES: Marcar un día: festivo (la secuencia corre), partido simulado o evaluación.</summary>
public sealed class MicroDayMarkDto
{
    public string Kind { get; set; } = string.Empty;
    public string? Note { get; set; }
}

public sealed class MicroDayMarkResultDto
{
    /// <summary>ES: Sesiones programadas que cambiaron de día (festivo).</summary>
    public int Moved { get; set; }
    public List<string> Notes { get; set; } = new();
}

public sealed class MicroPlanSaveResultDto
{
    public int Created { get; set; }
    public int Replaced { get; set; }
    public List<string> Skipped { get; set; } = new();
    public List<Guid> SessionIds { get; set; } = new();
}
