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
}
