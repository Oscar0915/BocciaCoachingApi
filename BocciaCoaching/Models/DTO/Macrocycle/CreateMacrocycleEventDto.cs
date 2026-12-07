namespace BocciaCoaching.Models.DTO.Macrocycle
{
    public class CreateMacrocycleEventDto
    {
        public string Name { get; set; } = string.Empty;

        /// <summary>competencia, concentracion, evaluacion, descanso, campus, controlTecnico, intercambio</summary>
        public string Type { get; set; } = string.Empty;

        /// <summary>Nivel del evento (para competencias): local, nacional, internacional</summary>
        public string? Level { get; set; }

        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public string? Location { get; set; }
        /// <summary>ES: Ciudad o región del catálogo geográfico (municipio (DIVIPOLA/IBGE), ISO 3166-2 o país).</summary>
        public string? PlaceCode { get; set; }
        public string? Notes { get; set; }

        /// <summary>ES: Evento del macrociclo general del que viene (lo usa la generación desde el macro general).</summary>
        public Guid? TeamEventId { get; set; }
    }
}
