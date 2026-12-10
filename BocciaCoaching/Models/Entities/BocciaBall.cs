using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: Bola de boccia de un atleta BC3. Cada bola se calibra por separado: a qué altura de la
    /// rampa se suelta (caída libre, sin empujar) y hasta dónde llega en la cancha.
    /// </summary>
    [Table("BocciaBall")]
    public class BocciaBall
    {
        [Key]
        public Guid BocciaBallId { get; set; }

        public Guid AthleteId { get; set; }

        /// <summary>ES: "roja" o "azul".</summary>
        [MaxLength(10)]
        public string Color { get; set; } = "roja";

        /// <summary>ES: Nombre o apodo de la bola ("La dura", "R3"...).</summary>
        [MaxLength(60)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(200)]
        public string? Notes { get; set; }

        /// <summary>ES: Elegida entre las 6 con las que va a jugar (máximo 6 por color).</summary>
        public bool Selected { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? UpdatedAt { get; set; }

        public ICollection<BocciaBallCalibration> Calibrations { get; set; } = new List<BocciaBallCalibration>();
    }

    /// <summary>ES: Una medición de calibración: soltada a [RampHeightCm] llegó a [DistanceCm].</summary>
    [Table("BocciaBallCalibration")]
    public class BocciaBallCalibration
    {
        [Key]
        public Guid BocciaBallCalibrationId { get; set; }

        public Guid BocciaBallId { get; set; }

        [ForeignKey(nameof(BocciaBallId))]
        public BocciaBall? Ball { get; set; }

        /// <summary>ES: Altura de la rampa donde se suelta la bola (cm, medida vertical).</summary>
        public double RampHeightCm { get; set; }

        /// <summary>ES: Distancia que recorrió en la cancha desde la salida de la rampa (cm).</summary>
        public double DistanceCm { get; set; }

        public DateTime MeasuredAt { get; set; } = DateTime.Now;

        /// <summary>ES: Piso donde se midió: "baldosa", "taraflex" o "madera". La bola corre distinto en cada uno.</summary>
        [MaxLength(12)]
        public string Floor { get; set; } = BallFloors.Baldosa;
    }

    /// <summary>ES: Tipos de piso para calibrar las bolas.</summary>
    public static class BallFloors
    {
        public const string Baldosa = "baldosa";
        public const string Taraflex = "taraflex";
        public const string Madera = "madera";

        public static readonly string[] All = [Baldosa, Taraflex, Madera];

        /// <summary>ES: Normaliza lo que envía el cliente; null si no es un piso válido.</summary>
        public static string? Normalize(string? floor) => (floor ?? "").Trim().ToLowerInvariant() switch
        {
            "" or "baldosa" or "ceramica" or "cerámica" or "tile" => Baldosa,
            "taraflex" or "teraflex" or "tarafex" or "sintetico" or "sintético" => Taraflex,
            "madera" or "parque" or "parqué" or "wood" => Madera,
            _ => null,
        };
    }
}
