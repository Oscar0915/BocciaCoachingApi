namespace BocciaCoaching.Models.DTO.Macrocycle
{
    /// <summary>Cambia el nombre o el tipo de una etapa (período) del macrociclo.</summary>
    public class UpdateMacrocyclePeriodDto
    {
        public Guid MacrocyclePeriodId { get; set; }

        /// <summary>Nuevo nombre (opcional).</summary>
        public string? Name { get; set; }

        /// <summary>preparatorioGeneral, preparatorioEspecial, competitivo o transicion (opcional).</summary>
        public string? Type { get; set; }
    }

    /// <summary>Cambia el modelo de planificación de un macrociclo y recalcula su estructura.</summary>
    public class ChangePlanningModelDto
    {
        public Guid MacrocycleId { get; set; }

        /// <summary>"bloques" o "clasico".</summary>
        public string PlanningModel { get; set; } = "bloques";
    }

    /// <summary>Cambia el nombre, el tipo o el objetivo de un mesociclo.</summary>
    public class UpdateMesocycleDto
    {
        public Guid MesocycleId { get; set; }
        public string? Name { get; set; }

        /// <summary>introductorio, desarrollador, estabilizador, competitivo, recuperacion o precompetitivo.</summary>
        public string? Type { get; set; }

        public string? Objective { get; set; }
    }
}
