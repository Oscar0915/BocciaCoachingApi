using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: Quién puede ver una parte del perfil de la comunidad: todos, seguidores, el equipo o solo el dueño.
    /// </summary>
    public static class ProfileVisibility
    {
        public const string Public = "public";
        public const string Followers = "followers";
        public const string Team = "team";
        public const string Private = "private";

        public static readonly string[] All = { Public, Followers, Team, Private };

        /// <summary>ES: Valor válido o null.</summary>
        public static string? Normalize(string? value)
        {
            var v = (value ?? string.Empty).Trim().ToLowerInvariant();
            return All.Contains(v) ? v : null;
        }

        /// <summary>
        /// ES: Si un lector puede ver algo con esta visibilidad. El dueño lo ve todo; "followers" exige seguir
        /// al dueño y "team" compartir un equipo activo con él. Un valor desconocido se trata como privado.
        /// </summary>
        public static bool CanSee(string? visibility, bool isOwner, bool follows, bool sameTeam) => isOwner || (Normalize(visibility) ?? Private) switch
        {
            Public => true,
            Followers => follows,
            Team => sameTeam,
            _ => false,
        };
    }

    /// <summary>ES: Presentación del perfil de la comunidad (una por usuario).</summary>
    [Table("CommunityProfile")]
    public class CommunityProfile
    {
        [Key]
        public Guid UserId { get; set; }

        [MaxLength(120)]
        public string? Headline { get; set; }

        [MaxLength(1000)]
        public string? Bio { get; set; }

        public int? YearsExperience { get; set; }

        [MaxLength(120)]
        public string? Education { get; set; }

        [MaxLength(120)]
        public string? Languages { get; set; }

        [MaxLength(120)]
        public string? OtherRoles { get; set; }

        /// <summary>ES: Visibilidad de la presentación (titular, biografía y datos rápidos).</summary>
        [MaxLength(12)]
        public string Visibility { get; set; } = ProfileVisibility.Public;

        /// <summary>ES: Visibilidad de "Logros de mis deportistas" (logros en los que lo marcaron sus deportistas).</summary>
        [MaxLength(12)]
        public string AthletesVisibility { get; set; } = ProfileVisibility.Public;

        public DateTime UpdatedAt { get; set; }
    }

    /// <summary>ES: Un logro o una experiencia del perfil de la comunidad, cada uno con su visibilidad.</summary>
    [Table("CommunityProfileItem")]
    public class CommunityProfileItem
    {
        [Key]
        public Guid CommunityProfileItemId { get; set; }

        public Guid UserId { get; set; }

        /// <summary>ES: achievement | experience.</summary>
        [MaxLength(12)]
        public string Kind { get; set; } = CommunityItemKinds.Achievement;

        /// <summary>ES: Logros: gold | silver | bronze | title | certification | award.</summary>
        [MaxLength(16)]
        public string? Category { get; set; }

        [MaxLength(150)]
        public string Title { get; set; } = string.Empty;

        /// <summary>ES: Evento (logro) o equipo, club u organización (experiencia).</summary>
        [MaxLength(150)]
        public string? Organization { get; set; }

        [MaxLength(120)]
        public string? Place { get; set; }

        /// <summary>ES: Año del logro o año de inicio de la experiencia.</summary>
        public int? StartYear { get; set; }

        /// <summary>ES: Año de fin de la experiencia; null = actual.</summary>
        public int? EndYear { get; set; }

        [MaxLength(500)]
        public string? Description { get; set; }

        [MaxLength(12)]
        public string Visibility { get; set; } = ProfileVisibility.Public;

        public DateTime CreatedAt { get; set; }

        public DateTime UpdatedAt { get; set; }
    }

    public static class CommunityItemKinds
    {
        public const string Achievement = "achievement";
        public const string Experience = "experience";

        public static readonly string[] AchievementCategories = { "gold", "silver", "bronze", "title", "certification", "award" };
    }
}
