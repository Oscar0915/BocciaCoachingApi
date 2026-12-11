namespace BocciaCoaching.Models.DTO.Macrocycle
{
    public class MacrocycleResponseDto
    {
        public Guid MacrocycleId { get; set; }
        public Guid AthleteId { get; set; }
        public string AthleteName { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public string? Notes { get; set; }
        public Guid CoachId { get; set; }
        public Guid TeamId { get; set; }
        public DateTime CreatedAt { get; set; }
        /// <summary>ES: Archivado (historial). Null: es el macro activo del atleta.</summary>
        public DateTime? ArchivedAt { get; set; }
        /// <summary>ES: Quien edita el macro (los demás entrenadores del atleta solo lo ven y proponen cambios).</summary>
        public string? EditorName { get; set; }
        public DateTime? UpdatedAt { get; set; }

        public List<MacrocycleEventResponseDto> Events { get; set; } = new();
        public List<MacrocyclePeriodResponseDto> Periods { get; set; } = new();
        public List<MesocycleResponseDto> Mesocycles { get; set; } = new();
        public List<MicrocycleResponseDto> Microcycles { get; set; } = new();
    }

    public class MacrocycleEventResponseDto
    {
        public Guid MacrocycleEventId { get; set; }
        public string Name { get; set; } = string.Empty;

        /// <summary>competencia, concentracion, evaluacion, descanso, campus, controlTecnico, intercambio</summary>
        public string Type { get; set; } = string.Empty;

        /// <summary>Nivel del evento: local, nacional, internacional</summary>
        public string? Level { get; set; }

        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public string? Location { get; set; }
        /// <summary>ES: Ciudad o región del catálogo geográfico (municipio (DIVIPOLA/IBGE), ISO 3166-2 o país).</summary>
        public string? PlaceCode { get; set; }
        public string? Notes { get; set; }

        /// <summary>ES: Evento del macrociclo general del equipo del que viene (null = propio del atleta).</summary>
        public Guid? TeamEventId { get; set; }
    }

    public class MacrocyclePeriodResponseDto
    {
        public Guid MacrocyclePeriodId { get; set; }
        public string Name { get; set; } = string.Empty;

        /// <summary>preparatorioGeneral, preparatorioEspecial, competitivo, transicion, precompetitivo</summary>
        public string Type { get; set; } = string.Empty;

        /// <summary>Código corto de la etapa: G1, E1, P1, C1, G2, E2, P2, C2, TO</summary>
        public string? StageCode { get; set; }

        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public int Weeks { get; set; }
    }

    public class MesocycleResponseDto
    {
        public Guid MesocycleId { get; set; }
        public int Number { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public int Weeks { get; set; }
        public string? Objective { get; set; }
    }

    public class MicrocycleResponseDto
    {
        public Guid MicrocycleId { get; set; }
        public int Number { get; set; }
        public int WeekNumber { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }

        /// <summary>ordinario, choque, estabilizacion, intensidad, activacion, competitivo, recuperacion, descarga, evaluacion</summary>
        public string Type { get; set; } = string.Empty;

        public string? PeriodName { get; set; }
        public string? MesocycleName { get; set; }
        public bool HasPeakPerformance { get; set; }

        /// <summary>Carga semanal de 0.0 a 1.0 (0% a 100%) - corresponde al gráfico de barras</summary>
        public double LoadPercentage { get; set; }

        public TrainingDistributionDto? TrainingDistribution { get; set; }

        /// <summary>Id del tipo de microciclo del catálogo (nullable)</summary>
        public Guid? MicrocycleTypeId { get; set; }

        /// <summary>Nombre del tipo de microciclo del catálogo (nullable)</summary>
        public string? MicrocycleTypeName { get; set; }

        /// <summary>Código corto del tipo de microciclo, ej: μ1, μ2</summary>
        public string? MicrocycleTypeShortCode { get; set; }

        /// <summary>Días de la semana con sus porcentajes de lanzamiento para este microciclo</summary>
        public List<MicrocycleDayResponseDto> Days { get; set; } = new();
    }

    public class MicrocycleDayResponseDto
    {
        public Guid MicrocycleDayId { get; set; }
        public string DayOfWeek { get; set; } = string.Empty;
        public double ThrowPercentage { get; set; }

        /// <summary>false = heredado del catálogo, true = personalizado</summary>
        public bool IsCustom { get; set; }
    }
}

