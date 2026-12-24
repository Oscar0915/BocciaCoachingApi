using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: Competencia (torneo) que organiza un entrenador para sus atletas o una entidad para su gente.
    /// La convocatoria es informativa (notificación al atleta) y, al registrar los resultados, cada uno
    /// alimenta el palmarés del atleta (<see cref="AthleteAchievement"/>).
    /// </summary>
    [Table("Competition")]
    public class Competition
    {
        [Key]
        public Guid CompetitionId { get; set; } = Guid.NewGuid();

        [MaxLength(200)]
        public string Name { get; set; } = string.Empty;

        /// <summary>ES: local | regional | nacional | internacional (igual que el palmarés).</summary>
        [MaxLength(20)]
        public string Level { get; set; } = "local";

        /// <summary>ES: Categorías de la competencia, separadas por coma ("BC1,BC3"); las cuatro = todas; null = sin indicar.</summary>
        [MaxLength(20)]
        public string? Category { get; set; }

        /// <summary>ES: individual | parejas | equipos</summary>
        [MaxLength(20)]
        public string? Modality { get; set; }

        /// <summary>ES: Ciudad / sede del torneo.</summary>
        [MaxLength(150)]
        public string? Location { get; set; }

        /// <summary>ES: Sede en el catálogo de división política: municipio (DIVIPOLA/IBGE), ISO 3166-2 o país.</summary>
        [MaxLength(10)]
        public string? PlaceCode { get; set; }

        public DateTime StartDate { get; set; }

        public DateTime? EndDate { get; set; }

        [MaxLength(1000)]
        public string? Notes { get; set; }

        /// <summary>ES: scheduled | done | cancelled</summary>
        [MaxLength(12)]
        public string Status { get; set; } = "scheduled";

        /// <summary>ES: Quien la creó (entrenador, o administrador de la entidad).</summary>
        public Guid CreatedById { get; set; }

        /// <summary>ES: Si es de una entidad; null cuando es del entrenador.</summary>
        public Guid? OrganizationId { get; set; }

        /// <summary>ES: Hay cambios en la tabla de participantes que aún no se pasan al palmarés.</summary>
        public bool ResultsPending { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    /// <summary>ES: Atleta convocado a una competencia, y su resultado cuando se registra.</summary>
    [Table("CompetitionAthlete")]
    public class CompetitionAthlete
    {
        [Key]
        public Guid CompetitionAthleteId { get; set; } = Guid.NewGuid();

        public Guid CompetitionId { get; set; }

        public Guid AthleteId { get; set; }

        /// <summary>ES: oro | plata | bronce | participacion (null hasta registrar el resultado).</summary>
        [MaxLength(20)]
        public string? Medal { get; set; }

        /// <summary>ES: Puesto final (opcional, ej. 4).</summary>
        public int? Position { get; set; }

        /// <summary>ES: Entrada del palmarés creada con el resultado.</summary>
        public Guid? AchievementId { get; set; }

        public DateTime CreatedAt { get; set; }
    }

    /// <summary>
    /// ES: Un participante de la competencia: un atleta en los individuales, o una pareja o un equipo.
    /// Incluye a los de otras delegaciones, tengan o no cuenta en la app.
    /// </summary>
    [Table("CompetitionEntry")]
    public class CompetitionEntry
    {
        [Key]
        public Guid CompetitionEntryId { get; set; } = Guid.NewGuid();

        public Guid CompetitionId { get; set; }

        /// <summary>ES: bc1 | bc2 | bc3 | bc4 | parejas_bc3 | parejas_bc4 | equipos</summary>
        [MaxLength(20)]
        public string Event { get; set; } = string.Empty;

        /// <summary>ES: femenina | masculina | unica (parejas y equipos son mixtos: unica).</summary>
        [MaxLength(12)]
        public string Branch { get; set; } = "unica";

        /// <summary>ES: Delegación que representa (departamento, liga, club o país).</summary>
        [MaxLength(150)]
        public string Delegation { get; set; } = string.Empty;

        /// <summary>ES: Puesto final; null mientras no se conozca.</summary>
        public int? Position { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    /// <summary>ES: Persona de un participante: una en los individuales, dos en parejas y tres en equipos.</summary>
    [Table("CompetitionEntryMember")]
    public class CompetitionEntryMember
    {
        [Key]
        public Guid CompetitionEntryMemberId { get; set; } = Guid.NewGuid();

        public Guid CompetitionEntryId { get; set; }

        public Guid CompetitionId { get; set; }

        /// <summary>ES: Su cuenta en Boccia Coaching, si se eligió de las sugerencias.</summary>
        public Guid? LinkedUserId { get; set; }

        [MaxLength(100)]
        public string FirstName { get; set; } = string.Empty;

        [MaxLength(100)]
        public string LastName { get; set; } = string.Empty;

        public int SortOrder { get; set; }

        /// <summary>ES: Logro del palmarés creado con este resultado (solo los atletas de quien la registra).</summary>
        public Guid? AchievementId { get; set; }
    }

    /// <summary>
    /// ES: Atleta convocado que todavía no tiene cuenta. Con correo se une solo al registrarse con él;
    /// si no, por nombre, cuando quien gestiona la competencia confirma la coincidencia.
    /// </summary>
    [Table("CompetitionGuest")]
    public class CompetitionGuest
    {
        [Key]
        public Guid CompetitionGuestId { get; set; } = Guid.NewGuid();

        public Guid CompetitionId { get; set; }

        [MaxLength(100)]
        public string FirstName { get; set; } = string.Empty;

        [MaxLength(100)]
        public string LastName { get; set; } = string.Empty;

        /// <summary>ES: BC1 | BC2 | BC3 | BC4, si se indicó.</summary>
        [MaxLength(10)]
        public string? Category { get; set; }

        /// <summary>ES: Correo del atleta (o de su acudiente), en minúsculas.</summary>
        [MaxLength(256)]
        public string? Email { get; set; }

        public Guid CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }

        /// <summary>ES: Cuenta con la que quedó unido; desde ahí es un convocado más.</summary>
        public Guid? LinkedUserId { get; set; }
        public DateTime? LinkedAt { get; set; }
    }

    /// <summary>
    /// ES: Posible cuenta para alguien sin cuenta de la competencia (un convocado o un participante
    /// escrito a mano), encontrada por el nombre. Nunca se une sola: la confirma quien gestiona.
    /// </summary>
    [Table("CompetitionMatch")]
    public class CompetitionMatch
    {
        [Key]
        public Guid CompetitionMatchId { get; set; } = Guid.NewGuid();

        public Guid CompetitionId { get; set; }

        /// <summary>ES: guest (convocado sin cuenta) | member (participante de la tabla).</summary>
        [MaxLength(8)]
        public string SourceKind { get; set; } = "guest";

        public Guid SourceId { get; set; }

        public Guid CandidateUserId { get; set; }

        /// <summary>ES: Además del nombre coincide la categoría.</summary>
        public bool SameCategory { get; set; }

        /// <summary>ES: pending | linked | dismissed</summary>
        [MaxLength(10)]
        public string Status { get; set; } = "pending";

        public DateTime CreatedAt { get; set; }
        public Guid? DecidedById { get; set; }
        public DateTime? DecidedAt { get; set; }
    }
}
