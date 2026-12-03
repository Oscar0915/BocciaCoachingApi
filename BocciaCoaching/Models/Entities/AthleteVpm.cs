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
    }
}
