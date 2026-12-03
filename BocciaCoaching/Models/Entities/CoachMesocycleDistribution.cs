using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: Distribución del entrenamiento (porcentajes de 0.0 a 1.0) que un entrenador define
    /// para cada tipo de mesociclo (introductorio, desarrollador, estabilizador, precompetitivo,
    /// competitivo, recuperacion). Las semanas de sus macrociclos toman la distribución del tipo
    /// de mesociclo al que pertenecen. La tabla la crea <c>StatisticsMaintenanceService</c>.
    /// </summary>
    [Table("CoachMesocycleDistribution")]
    public class CoachMesocycleDistribution
    {
        [Key]
        public Guid CoachMesocycleDistributionId { get; set; } = Guid.NewGuid();

        public Guid CoachId { get; set; }

        [MaxLength(30)]
        public string MesocycleType { get; set; } = string.Empty;

        public double FisicaGeneral { get; set; }
        public double FisicaEspecial { get; set; }
        public double Tecnica { get; set; }
        public double Tactica { get; set; }
        public double Teorica { get; set; }
        public double Psicologica { get; set; }

        public DateTime UpdatedAt { get; set; }
    }
}
