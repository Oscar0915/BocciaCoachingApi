using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: VPM base de un atleta (volumen máximo de práctica: lanzamientos de una sesión al 100 %).
    /// El generador de microciclos lo ajusta según la etapa del macrociclo. La tabla la crea
    /// <c>StatisticsMaintenanceService</c>.
    /// </summary>
    [Table("AthleteVpm")]
    public class AthleteVpm
    {
        [Key]
        public Guid AthleteId { get; set; }

        public int BaseVpm { get; set; }

        public Guid? UpdatedById { get; set; }

        public DateTime UpdatedAt { get; set; }

        // ── Prueba de tiempo (10 bolas) y sesión de referencia ──────────

        /// <summary>ES: Segundos que tarda el atleta en una bola (acomodarse + gesto + recoger).</summary>
        public double? SecondsPerBall { get; set; }

        /// <summary>ES: Duración de la sesión de referencia del atleta, en minutos.</summary>
        public int? SessionMinutes { get; set; }

        /// <summary>ES: Minutos de la sesión para preparación física general.</summary>
        public int? PhysicalMinutes { get; set; }

        /// <summary>ES: Minutos de la sesión para preparación teórica.</summary>
        public int? TheoryMinutes { get; set; }

        /// <summary>ES: Minutos de la sesión para preparación psicológica.</summary>
        public int? PsychologyMinutes { get; set; }

        /// <summary>ES: manual | tiempo (calculado con la prueba de 10 bolas).</summary>
        [MaxLength(10)]
        public string? VpmSource { get; set; }
    }
}
