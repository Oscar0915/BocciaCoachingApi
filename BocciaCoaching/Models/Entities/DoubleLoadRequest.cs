using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: Autorización de doble carga. Cuando el atleta entrena con la Selección (equipo de nivel
    /// federación) un día, el entrenador de otro equipo (regional, liga o club) no puede programarle
    /// sesión ese día sin que un entrenador de la Selección lo autorice.
    /// </summary>
    [Table("DoubleLoadRequest")]
    public class DoubleLoadRequest
    {
        public const string Pending = "pendiente";
        public const string Approved = "aprobada";
        public const string Rejected = "rechazada";
        public const string Cancelled = "cancelada";

        [Key]
        public Guid DoubleLoadRequestId { get; set; } = Guid.NewGuid();

        public Guid AthleteId { get; set; }

        /// <summary>ES: Día pedido (solo la fecha).</summary>
        public DateTime Date { get; set; }

        /// <summary>ES: Entrenador que pide (equipo de menor nivel).</summary>
        public Guid RequesterId { get; set; }
        public Guid RequesterTeamId { get; set; }

        /// <summary>ES: Semana del equipo que pide, para volver al planificador.</summary>
        public Guid MicrocycleId { get; set; }

        /// <summary>ES: Equipo de la Selección que autoriza.</summary>
        public Guid NationalTeamId { get; set; }

        [MaxLength(500)]
        public string? Reason { get; set; }

        /// <summary>ES: pendiente | aprobada | rechazada | cancelada.</summary>
        [MaxLength(12)]
        public string Status { get; set; } = Pending;

        public Guid? DecidedById { get; set; }
        public DateTime? DecidedAt { get; set; }

        [MaxLength(500)]
        public string? DecisionNote { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    }
}
