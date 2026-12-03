using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: Prueba de tiempo de un atleta: lanza 10 bolas y se cronometra cada una en tres
    /// momentos (acomodarse en el box, hacer el gesto y recoger la bola). El promedio de las
    /// 10 es lo que tarda el atleta en una bola, y con eso se calcula su VPM y la duración
    /// de sus sesiones.
    /// </summary>
    [Table("AthleteThrowTimeTest")]
    public class AthleteThrowTimeTest
    {
        [Key]
        public Guid AthleteThrowTimeTestId { get; set; } = Guid.NewGuid();

        public Guid AthleteId { get; set; }
        public Guid? CoachId { get; set; }
        public DateTime TestDate { get; set; }

        /// <summary>ES: Lanzamientos en JSON: [{ "setup": 4.2, "gesture": 3.1, "collect": 6.0 }, …]</summary>
        [Column(TypeName = "text")]
        public string ThrowsJson { get; set; } = "[]";

        /// <summary>ES: Promedios en segundos de cada momento.</summary>
        public double SetupAverage { get; set; }
        public double GestureAverage { get; set; }
        public double CollectAverage { get; set; }

        /// <summary>ES: Segundos por bola (suma de los tres promedios).</summary>
        public double SecondsPerBall { get; set; }

        [MaxLength(500)]
        public string? Notes { get; set; }
    }
}
