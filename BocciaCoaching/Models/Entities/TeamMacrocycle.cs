using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: Macrociclo general del equipo: el calendario completo de la temporada con todos los
    /// eventos, indicando qué atletas van a cada uno. A partir de él se generan (y se mantienen
    /// sincronizados) los macrociclos individuales de cada atleta.
    /// </summary>
    [Table("TeamMacrocycle")]
    public class TeamMacrocycle
    {
        [Key]
        public Guid TeamMacrocycleId { get; set; } = Guid.NewGuid();
        public Guid TeamId { get; set; }
        public Guid CoachId { get; set; }

        [MaxLength(150)]
        public string Name { get; set; } = string.Empty;
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }

        [MaxLength(1000)]
        public string? Notes { get; set; }

        /// <summary>ES: bloques | clasico</summary>
        [MaxLength(20)]
        public string? PlanningModel { get; set; }

        /// <summary>ES: Atletas que participan (JSON con sus ids).</summary>
        [Column(TypeName = "text")]
        public string AthleteIdsJson { get; set; } = "[]";

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }
        public DateTime? GeneratedAt { get; set; }

        public ICollection<TeamMacrocycleEvent> Events { get; set; } = new List<TeamMacrocycleEvent>();
        public ICollection<TeamMacrocycleLink> Links { get; set; } = new List<TeamMacrocycleLink>();
    }

    /// <summary>ES: Evento del calendario general con los atletas que van.</summary>
    [Table("TeamMacrocycleEvent")]
    public class TeamMacrocycleEvent
    {
        [Key]
        public Guid TeamMacrocycleEventId { get; set; } = Guid.NewGuid();
        public Guid TeamMacrocycleId { get; set; }

        [ForeignKey("TeamMacrocycleId")]
        public TeamMacrocycle? TeamMacrocycle { get; set; }

        [MaxLength(150)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(30)]
        public string Type { get; set; } = string.Empty;

        /// <summary>ES: local | regional | nacional | internacional</summary>
        [MaxLength(20)]
        public string? Level { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }

        [MaxLength(200)]
        public string? Location { get; set; }
        /// <summary>ES: Ciudad o región del catálogo geográfico: municipio (DIVIPOLA/IBGE), ISO 3166-2 o país.</summary>
        [MaxLength(10)]
        public string? PlaceCode { get; set; }

        [MaxLength(1000)]
        public string? Notes { get; set; }

        /// <summary>ES: Atletas que van al evento (JSON). Vacío = todos los del macrociclo general.</summary>
        [Column(TypeName = "text")]
        public string AthleteIdsJson { get; set; } = "[]";
    }

    /// <summary>ES: Macrociclo individual generado para un atleta desde el macrociclo general.</summary>
    [Table("TeamMacrocycleLink")]
    public class TeamMacrocycleLink
    {
        [Key]
        public Guid TeamMacrocycleLinkId { get; set; } = Guid.NewGuid();
        public Guid TeamMacrocycleId { get; set; }

        [ForeignKey("TeamMacrocycleId")]
        public TeamMacrocycle? TeamMacrocycle { get; set; }
        public Guid AthleteId { get; set; }
        public Guid MacrocycleId { get; set; }
        public DateTime SyncedAt { get; set; } = DateTime.UtcNow;
    }
}
