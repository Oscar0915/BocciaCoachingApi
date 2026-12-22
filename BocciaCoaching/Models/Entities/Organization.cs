using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: Entidad (federación, liga, club...) que compra un paquete con cupos de entrenadores y atletas.
    /// Sus administradores invitan a los miembros, arman equipos y ven el rendimiento de los atletas.
    /// El paquete lo asigna el equipo de Boccia Coaching desde el back office.
    /// </summary>
    [Table("Organization")]
    public class Organization
    {
        [Key]
        public Guid OrganizationId { get; set; }

        [MaxLength(120)]
        public string Name { get; set; } = string.Empty;

        /// <summary>ES: federacion | liga | club | otra.</summary>
        [MaxLength(20)]
        public string Kind { get; set; } = "liga";

        [MaxLength(60)]
        public string? Country { get; set; }

        /// <summary>ES: Plan que usan los miembros mientras el paquete está vigente.</summary>
        public Guid? SubscriptionTypeId { get; set; }

        public int CoachSeats { get; set; }

        public int AthleteSeats { get; set; }

        /// <summary>ES: Fin del paquete (null = sin vencimiento).</summary>
        public DateTime? EndsAt { get; set; }

        /// <summary>ES: active | suspended.</summary>
        [MaxLength(12)]
        public string Status { get; set; } = "active";

        [MaxLength(1000)]
        public string? Notes { get; set; }

        public DateTime CreatedAt { get; set; }

        public DateTime? UpdatedAt { get; set; }
    }

    /// <summary>
    /// ES: Administrador, entrenador o atleta de una entidad. Las invitaciones también son filas
    /// (estado invited, por correo); al aceptar, el miembro autoriza que la entidad vea su rendimiento.
    /// </summary>
    [Table("OrganizationMember")]
    public class OrganizationMember
    {
        [Key]
        public Guid OrganizationMemberId { get; set; }

        public Guid OrganizationId { get; set; }

        /// <summary>ES: Cuenta del miembro (null mientras la invitación es a un correo sin cuenta).</summary>
        public Guid? UserId { get; set; }

        [MaxLength(200)]
        public string? Email { get; set; }

        /// <summary>ES: admin | coach | athlete.</summary>
        [MaxLength(10)]
        public string Role { get; set; } = "athlete";

        /// <summary>ES: invited | active | declined | cancelled | left | removed.</summary>
        [MaxLength(10)]
        public string Status { get; set; } = "invited";

        /// <summary>ES: Equipo al que entra al aceptar (opcional).</summary>
        public Guid? TeamId { get; set; }

        public Guid? InvitedById { get; set; }

        public DateTime InvitedAt { get; set; }

        /// <summary>ES: Al aceptar: autoriza que la entidad vea su rendimiento.</summary>
        public DateTime? JoinedAt { get; set; }

        public DateTime? EndedAt { get; set; }
    }
}
