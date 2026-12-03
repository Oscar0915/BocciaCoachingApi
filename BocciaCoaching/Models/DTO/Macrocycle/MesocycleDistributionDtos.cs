namespace BocciaCoaching.Models.DTO.Macrocycle
{
    /// <summary>Distribución de un tipo de mesociclo para el entrenador.</summary>
    public class MesocycleDistributionDto
    {
        /// <summary>introductorio, desarrollador, estabilizador, precompetitivo, competitivo o recuperacion.</summary>
        public string MesocycleType { get; set; } = string.Empty;

        public string Label { get; set; } = string.Empty;

        /// <summary>true si el entrenador la definió; false = valores sugeridos (no se aplican).</summary>
        public bool IsCustom { get; set; }

        /// <summary>Porcentajes de 0.0 a 1.0 (suman 1.0).</summary>
        public TrainingDistributionDto Distribution { get; set; } = new();

        public DateTime? UpdatedAt { get; set; }
    }

    public class SaveMesocycleDistributionsDto
    {
        public List<SaveMesocycleDistributionItemDto> Items { get; set; } = new();

        /// <summary>Opcional: macrociclos a los que se aplica de inmediato.</summary>
        public List<Guid>? ApplyToMacrocycleIds { get; set; }
    }

    public class SaveMesocycleDistributionItemDto
    {
        public string MesocycleType { get; set; } = string.Empty;
        public TrainingDistributionDto Distribution { get; set; } = new();
    }

    public class ApplyMesocycleDistributionResultDto
    {
        public Guid MacrocycleId { get; set; }

        /// <summary>Semanas cuya distribución se reemplazó.</summary>
        public int WeeksUpdated { get; set; }

        /// <summary>Semanas sin cambios porque su tipo de mesociclo no tiene distribución definida.</summary>
        public int WeeksSkipped { get; set; }
    }
}
