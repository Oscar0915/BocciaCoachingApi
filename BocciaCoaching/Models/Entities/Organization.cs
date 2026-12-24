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

        /// <summary>ES: Cupos del equipo biomédico (fisioterapeutas, médicos, preparadores físicos, psicólogos).</summary>
        public int BiomedSeats { get; set; }

        /// <summary>ES: Fin del paquete (null = sin vencimiento).</summary>
        public DateTime? EndsAt { get; set; }

        /// <summary>ES: active | suspended.</summary>
        [MaxLength(12)]
        public string Status { get; set; } = "active";

        [MaxLength(1000)]
        public string? Notes { get; set; }

        // ── Perfil (lo edita la entidad; internacional) ──

        [MaxLength(20)]
        public string? ShortName { get; set; }

        [MaxLength(1000)]
        public string? Description { get; set; }

        /// <summary>ES: Logo en base64 (PNG, JPG o WebP, máx. 2 MB).</summary>
        public string? Logo { get; set; }

        [MaxLength(300)]
        public string? Website { get; set; }

        [MaxLength(200)]
        public string? Social { get; set; }

        /// <summary>ES: ISO 3166-1 alfa-2 (catálogo geográfico).</summary>
        [MaxLength(2)]
        public string? CountryCode { get; set; }

        [MaxLength(10)]
        public string? SubdivisionCode { get; set; }

        [MaxLength(80)]
        public string? SubdivisionName { get; set; }

        [MaxLength(10)]
        public string? MunicipalityCode { get; set; }

        [MaxLength(80)]
        public string? MunicipalityName { get; set; }

        /// <summary>ES: Ciudad escrita a mano (países sin municipios en el catálogo).</summary>
        [MaxLength(80)]
        public string? City { get; set; }

        [MaxLength(20)]
        public string? PostalCode { get; set; }

        [MaxLength(200)]
        public string? Address { get; set; }

        [MaxLength(200)]
        public string? ContactEmail { get; set; }

        /// <summary>ES: Teléfono en formato internacional (+57 300 000 0000).</summary>
        [MaxLength(30)]
        public string? Phone { get; set; }

        [MaxLength(200)]
        public string? LegalName { get; set; }

        /// <summary>ES: NIT, RUT, RFC, CUIT, RUC, CNPJ, NIF, EIN... o el nombre que escriba la entidad.</summary>
        [MaxLength(40)]
        public string? TaxIdType { get; set; }

        [MaxLength(40)]
        public string? TaxId { get; set; }

        [MaxLength(80)]
        public string? RegistryNumber { get; set; }

        [MaxLength(120)]
        public string? RegistryIssuer { get; set; }

        public DateTime? FoundedOn { get; set; }

        [MaxLength(120)]
        public string? RepName { get; set; }

        [MaxLength(80)]
        public string? RepTitle { get; set; }

        [MaxLength(40)]
        public string? RepDocType { get; set; }

        [MaxLength(40)]
        public string? RepDocNumber { get; set; }

        /// <summary>ES: [{ name, kind, code }].</summary>
        public string? AffiliationsJson { get; set; }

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

        /// <summary>ES: admin | coach | athlete | biomed (equipo biomédico).</summary>
        [MaxLength(10)]
        public string Role { get; set; } = "athlete";

        /// <summary>ES: Solo equipo biomédico: physio | doctor | trainer | psych.</summary>
        [MaxLength(12)]
        public string? Specialty { get; set; }

        /// <summary>
        /// ES: Solo equipo biomédico: equipos de la entidad cuyos atletas atiende (JSON con ids).
        /// Null = todos los atletas de la entidad.
        /// </summary>
        public string? TeamScopeJson { get; set; }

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
