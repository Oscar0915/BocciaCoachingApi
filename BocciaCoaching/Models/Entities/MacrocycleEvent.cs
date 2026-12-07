using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    [Table("MacrocycleEvent")]
    public class MacrocycleEvent
    {
        [Key]
        public Guid MacrocycleEventId { get; set; } = Guid.NewGuid();

        public Guid MacrocycleId { get; set; }

        [ForeignKey("MacrocycleId")]
        public Macrocycle? Macrocycle { get; set; }

        public string Name { get; set; } = string.Empty;

        /// <summary>competencia, concentracion, evaluacion, descanso, campus, controlTecnico, intercambio</summary>
        public string Type { get; set; } = string.Empty;

        /// <summary>
        /// Nivel del evento (aplicable a competencias): local, nacional, internacional.
        /// También puede usarse para clasificar evaluaciones o controles.
        /// </summary>
        [MaxLength(50)]
        public string? Level { get; set; }

        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }

        public string? Location { get; set; }
        /// <summary>ES: Ciudad o región del catálogo geográfico: municipio (DIVIPOLA/IBGE), ISO 3166-2 o país.</summary>
        [MaxLength(10)]
        public string? PlaceCode { get; set; }
        public string? Notes { get; set; }

        /// <summary>ES: Evento del macrociclo general del equipo del que viene (null = propio del atleta).</summary>
        public Guid? TeamEventId { get; set; }
    }
}

