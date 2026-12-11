using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    [Table("SessionSection")]
    public class SessionSection
    {
        [Key]
        public Guid SessionSectionId { get; set; }

        public Guid SessionPartId { get; set; }

        [ForeignKey("SessionPartId")]
        public SessionPart? SessionPart { get; set; }

        /// <summary>Nombre de la sección</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>Número de lanzamientos</summary>
        public int NumberOfThrows { get; set; }

        /// <summary>Estado de la sección: pendiente, en_proceso, completada, cancelada</summary>
        public string Status { get; set; } = "pendiente";

        /// <summary>true = diagonal propia, false = diagonal del rival</summary>
        public bool IsOwnDiagonal { get; set; } = true;

        public DateTime? StartTime { get; set; }
        public DateTime? EndTime { get; set; }

        /// <summary>Observación del entrenador</summary>
        [Column(TypeName = "text")]
        public string? Observation { get; set; }

        // ── Montaje del ejercicio en la cancha ─────────────────────────

        /// <summary>individual | pares | equipos</summary>
        [MaxLength(15)]
        public string? Modality { get; set; }

        /// <summary>Cajón de lanzamiento (1-6). Individual 3-4, pares 2-5, equipos 1-6.</summary>
        public int? Box { get; set; }

        /// <summary>Color de las bolas: roja | azul</summary>
        [MaxLength(10)]
        public string? BallColor { get; set; }

        /// <summary>Distancia del objetivo: corta | media | larga</summary>
        [MaxLength(10)]
        public string? Distance { get; set; }

        /// <summary>% de los lanzamientos con la mano derecha (el resto con la izquierda). Null = sin definir.</summary>
        public int? RightHandPercent { get; set; }

        /// <summary>ES: Distancia de trabajo en metros (0,5 a 12,5), además de corta/media/larga.</summary>
        public double? Meters { get; set; }

        /// <summary>Aciertos de la tanda que reporta el atleta (null = sin dato).</summary>
        public int? Hits { get; set; }

        /// <summary>ES: Aciertos que contó el entrenador (en vivo o al conducir la sesión).</summary>
        public int? CoachHits { get; set; }
        public DateTime? CoachHitsAt { get; set; }

        // ── Tandas ─────────────────────────────────────────────────────
        // Un ejercicio de 100 lanzamientos con tandas de 10 se guarda como 10 filas: cada tanda
        // con sus aciertos y su tiempo. Las tandas del mismo ejercicio comparten SetGroupId.

        /// <summary>ES: Ejercicio al que pertenece la tanda (null en sesiones anteriores a las tandas).</summary>
        public Guid? SetGroupId { get; set; }
        /// <summary>ES: Número de la tanda dentro del ejercicio (1..SetCount).</summary>
        public int? SetIndex { get; set; }
        /// <summary>ES: Cuántas tandas tiene el ejercicio.</summary>
        public int? SetCount { get; set; }
        /// <summary>ES: Lanzamientos por tanda que eligió el entrenador (0 = sin dividir).</summary>
        public int? SetSize { get; set; }

        // ── Ubicación de la blanca ─────────────────────────────────────
        /// <summary>ES: Posición de la bola blanca en cm: X a lo ancho (0–600, desde el cajón 1) y Y
        /// desde la línea de lanzamiento (0–1000). Cuadrícula de 50 cm.</summary>
        public int? JackX { get; set; }
        public int? JackY { get; set; }

        /// <summary>ES: Jugada del ejercicio (copiada del banco) para la animación del atleta.</summary>
        public string? PlayJson { get; set; }

        // ── Meta del ejercicio ─────────────────────────────────────────
        /// <summary>ES: "volumen" (lanzamientos fijos, con aciertos mínimos opcionales) o "aciertos"
        /// (volumen abierto: lanza hasta lograr <see cref="TargetHits"/>). Null = volumen sin meta.</summary>
        public string? GoalMode { get; set; }
        /// <summary>ES: Aciertos mínimos de la tanda (modo volumen).</summary>
        public int? MinHits { get; set; }
        /// <summary>ES: Aciertos pedidos (modo solo aciertos).</summary>
        public int? TargetHits { get; set; }
        /// <summary>ES: Tope de lanzamientos reservado del saldo (modo solo aciertos). Al terminar,
        /// NumberOfThrows pasa a ser los lanzamientos que de verdad usó.</summary>
        public int? PlannedThrows { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? UpdatedAt { get; set; }
    }
}

