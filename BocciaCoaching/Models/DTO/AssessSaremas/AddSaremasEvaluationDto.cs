namespace BocciaCoaching.Models.DTO.AssessSaremas
{
    public class AddSaremasEvaluationDto
    {
        public required string Description { get; set; }
        public required Guid TeamId { get; set; }
        public required Guid CoachId { get; set; }

        /// <summary>ES: una | ambas (ambas = el atleta lanza en cada zona con la derecha y luego con la izquierda).</summary>
        public string? HandMode { get; set; }
        /// <summary>ES: derecha | izquierda (solo con una mano).</summary>
        public string? Hand { get; set; }

        /// <summary>ES: Prueba diseñada por el entrenador (null = SAREMAS+ estándar de 28).</summary>
        public Guid? TemplateId { get; set; }

        /// <summary>ES: Diseño a usar; si viene, tiene prioridad sobre el de la plantilla.</summary>
        public SaremasPlanDto? Plan { get; set; }

        // Resueltos por el servicio antes de guardar.
        [System.Text.Json.Serialization.JsonIgnore]
        public string? ResolvedPlanJson { get; set; }
        [System.Text.Json.Serialization.JsonIgnore]
        public string? ResolvedTemplateName { get; set; }

    }
}

