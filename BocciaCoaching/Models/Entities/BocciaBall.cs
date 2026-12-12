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

        /// <summary>ES: Marca (Handi Life Sport, Ultimate Boccia...).</summary>
        [MaxLength(60)]
        public string? Brand { get; set; }

        /// <summary>ES: Modelo o referencia de la marca.</summary>
        [MaxLength(60)]
        public string? Model { get; set; }

        /// <summary>ES: Dureza: muy_blanda, blanda, media, dura o muy_dura (ver <see cref="BallSpecs"/>).</summary>
        [MaxLength(12)]
        public string? Hardness { get; set; }

        /// <summary>ES: Peso en gramos.</summary>
        public double? WeightG { get; set; }

        /// <summary>ES: Cubierta: cuero o sintetico.</summary>
        [MaxLength(12)]
        public string? Cover { get; set; }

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

        /// <summary>
        /// ES: La bola se salió de la cancha a esa altura ("Bola fuera"). No entra en la recta de
        /// calibración (no se sabe hasta dónde habría llegado); marca desde qué altura se sale.
        /// </summary>
        public bool IsOut { get; set; }
    }

    /// <summary>
    /// ES: Registro de cambios del juego de bolas: cuándo una bola entra (se elige para jugar) o sale.
    /// Con él se reconstruye qué bolas usaba el atleta en cada periodo y se compara su rendimiento.
    /// </summary>
    [Table("BocciaBallChange")]
    public class BocciaBallChange
    {
        [Key]
        public Guid BocciaBallChangeId { get; set; }

        public Guid AthleteId { get; set; }

        public Guid BocciaBallId { get; set; }

        /// <summary>ES: "entra" o "sale".</summary>
        [MaxLength(10)]
        public string Kind { get; set; } = "entra";

        /// <summary>ES: Datos de la bola en ese momento (la bola puede editarse o eliminarse después).</summary>
        [MaxLength(60)]
        public string BallName { get; set; } = string.Empty;

        [MaxLength(10)]
        public string Color { get; set; } = "roja";

        /// <summary>ES: "Mega Boccia · muy dura".</summary>
        [MaxLength(140)]
        public string? Detail { get; set; }

        public DateTime ChangedAt { get; set; } = DateTime.Now;
    }

    /// <summary>ES: Valores de la ficha de una bola.</summary>
    public static class BallSpecs
    {
        public static readonly string[] Hardness = ["muy_blanda", "blanda", "media", "dura", "muy_dura"];

        public static string? NormalizeHardness(string? v)
        {
            var s = (v ?? "").Trim().ToLowerInvariant().Replace(' ', '_');
            return Hardness.Contains(s) ? s : null;
        }

        public static string HardnessLabel(string? v) => v switch
        {
            "muy_blanda" => "muy blanda",
            "muy_dura" => "muy dura",
            null => "",
            _ => v,
        };

        public static string? NormalizeCover(string? v) => (v ?? "").Trim().ToLowerInvariant() switch
        {
            "cuero" or "leather" => "cuero",
            "sintetico" or "sintético" or "synthetic" => "sintetico",
            _ => null,
        };

        /// <summary>ES: "Mega Boccia · muy dura" (null si no tiene ficha).</summary>
        public static string? Summary(BocciaBall b)
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(b.Brand)) parts.Add(b.Brand!.Trim());
            if (!string.IsNullOrWhiteSpace(b.Hardness)) parts.Add(HardnessLabel(b.Hardness));
            return parts.Count == 0 ? null : string.Join(" · ", parts);
        }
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
