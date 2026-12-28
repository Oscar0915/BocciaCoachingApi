using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    [Table("SaremasThrow")]
    public class SaremasThrow
    {
        [Key]
        public Guid SaremasThrowId { get; set; }

        public Guid SaremasEvalId { get; set; }

        [ForeignKey("SaremasEvalId")]
        public SaremasEvaluation? SaremasEvaluation { get; set; }

        public Guid AthleteId { get; set; }

        [ForeignKey("AthleteId")]
        public User? Athlete { get; set; }

        /// <summary>Número del tiro (1–28)</summary>
        public int ThrowNumber { get; set; }

        /// <summary>Roja o Azul</summary>
        public string Diagonal { get; set; } = string.Empty;

        /// <summary>Componente técnico (Salida, Romper, Arrimar, etc.)</summary>
        public string TechnicalComponent { get; set; } = string.Empty;

        /// <summary>Puntaje (0–5)</summary>
        public int ScoreObtained { get; set; }

        /// <summary>
        /// ES: Puntaje exacto (0-5 con decimales, p. ej. 75 % = 3,75). null en los lanzamientos anteriores
        /// o de una app que solo envía el entero. <see cref="ScoreObtained"/> guarda siempre el redondeado.
        /// </summary>
        public double? ScoreValue { get; set; }

        /// <summary>ES: Puntaje con el que se calculan los resultados.</summary>
        [NotMapped]
        public double Score => ScoreValue ?? ScoreObtained;

        public string? Observations { get; set; }

        /// <summary>Tags separados por coma: Fuerza,Dirección,Cadencia,Trayectoria</summary>
        public string? FailureTags { get; set; }

        public bool Status { get; set; } = true;

        // Datos de cancha (solo para componente "Salida")
        public double? WhiteBallX { get; set; }
        public double? WhiteBallY { get; set; }
        public double? ColorBallX { get; set; }
        public double? ColorBallY { get; set; }
        public double? EstimatedDistance { get; set; }
        public double? LaunchPointX { get; set; }
        public double? LaunchPointY { get; set; }
        public double? DistanceToLaunchPoint { get; set; }

        /// <summary>
        /// ES: Posición de la cancha (metros) marcada para el grupo de 6 lanzamientos al que pertenece
        /// este. Los penales no la usan (null).
        /// </summary>
        public double? PositionX { get; set; }
        public double? PositionY { get; set; }

        public DateTime Timestamp { get; set; }

        /// <summary>ES: Mano del lanzamiento: derecha | izquierda (null = sin especificar).</summary>
        [System.ComponentModel.DataAnnotations.MaxLength(10)]
        public string? Hand { get; set; }

    }
}

