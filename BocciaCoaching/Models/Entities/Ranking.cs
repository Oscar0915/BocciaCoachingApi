using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: Una actualización de un ranking (mundial o de un país) para una prueba y una rama. Se carga desde
    /// el back office y los usuarios la ven cuando se publica. Las anteriores se conservan: de ahí sale
    /// cuántos puestos subió o bajó cada uno.
    /// </summary>
    [Table("RankingPublication")]
    public class RankingPublication
    {
        [Key]
        public Guid RankingPublicationId { get; set; } = Guid.NewGuid();

        /// <summary>ES: world | country</summary>
        [MaxLength(10)]
        public string Scope { get; set; } = "world";

        /// <summary>ES: País del ranking nacional (ISO alfa-2). Vacío en el mundial.</summary>
        [MaxLength(2)]
        public string CountryCode { get; set; } = string.Empty;

        /// <summary>ES: bc1 | bc2 | bc3 | bc4 | parejas_bc3 | parejas_bc4 | equipos</summary>
        [MaxLength(20)]
        public string Event { get; set; } = string.Empty;

        /// <summary>ES: femenina | masculina | unica (parejas y equipos).</summary>
        [MaxLength(12)]
        public string Branch { get; set; } = "unica";

        /// <summary>ES: Fecha del ranking según quien lo emite (no la de carga).</summary>
        public DateTime RankingDate { get; set; }

        /// <summary>ES: Quién lo emite (World Boccia, la federación del país).</summary>
        [MaxLength(150)]
        public string Source { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? SourceUrl { get; set; }

        /// <summary>ES: draft | published</summary>
        [MaxLength(12)]
        public string Status { get; set; } = "draft";

        public DateTime? PublishedAt { get; set; }

        public Guid CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    /// <summary>ES: Una fila del ranking: un atleta, o el país (o su dupla) en parejas y equipos.</summary>
    [Table("RankingEntry")]
    public class RankingEntry
    {
        [Key]
        public Guid RankingEntryId { get; set; } = Guid.NewGuid();

        public Guid RankingPublicationId { get; set; }

        /// <summary>ES: Puesto; puede haber empates.</summary>
        public int Position { get; set; }

        [MaxLength(200)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(2)]
        public string? CountryCode { get; set; }

        /// <summary>ES: Lo que decía el archivo cuando no se reconoció el país.</summary>
        [MaxLength(80)]
        public string? CountryText { get; set; }

        /// <summary>ES: Departamento, liga o club (rankings nacionales).</summary>
        [MaxLength(120)]
        public string? Region { get; set; }

        [Column(TypeName = "decimal(10,2)")]
        public decimal? Points { get; set; }

        /// <summary>ES: Cuenta del atleta en la app, confirmada por el back office.</summary>
        public Guid? LinkedUserId { get; set; }

        /// <summary>ES: El back office dijo que la cuenta sugerida no es esta persona: no se vuelve a sugerir.</summary>
        public bool LinkDismissed { get; set; }

        public int SortOrder { get; set; }
    }

    /// <summary>ES: Un atleta avisa que una fila es él; el back office lo confirma.</summary>
    [Table("RankingClaim")]
    public class RankingClaim
    {
        [Key]
        public Guid RankingClaimId { get; set; } = Guid.NewGuid();

        public Guid RankingEntryId { get; set; }
        public Guid RankingPublicationId { get; set; }
        public Guid UserId { get; set; }

        /// <summary>ES: pending | accepted | rejected</summary>
        [MaxLength(10)]
        public string Status { get; set; } = "pending";

        public DateTime CreatedAt { get; set; }
        public DateTime? ResolvedAt { get; set; }
    }
}
