using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: Marca de un día de la semana: festivo o día perdido (la secuencia de sesiones corre al
    /// siguiente día de entrenamiento), partido simulado o evaluación (ese día no lleva tandas).
    /// </summary>
    [Table("MicrocycleDayMark")]
    public class MicrocycleDayMark
    {
        public const string Holiday = "festivo";
        public const string SimulatedMatch = "partido_simulado";
        public const string Evaluation = "evaluacion";
        public static readonly string[] Kinds = { Holiday, SimulatedMatch, Evaluation };

        [Key]
        public Guid MicrocycleDayMarkId { get; set; } = Guid.NewGuid();
        public Guid MicrocycleId { get; set; }

        /// <summary>ES: lunes … domingo.</summary>
        [MaxLength(12)]
        public string DayOfWeek { get; set; } = string.Empty;

        [MaxLength(20)]
        public string Kind { get; set; } = Holiday;

        [MaxLength(200)]
        public string? Note { get; set; }

        public Guid? CreatedById { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}
