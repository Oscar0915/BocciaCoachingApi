using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: Ejercicio del banco creado por un entrenador. Los ejercicios del Modelo COA (los del
    /// planificador) se arman desde el catálogo técnico; cuando el administrador edita uno en el
    /// back office, sus cambios se guardan aquí con <see cref="BaseKey"/>.
    /// </summary>
    [Table("BankExercise")]
    public class BankExercise
    {
        public const string Private = "privado";
        public const string TeamOnly = "equipo";
        public const string Public = "publico";
        public static readonly string[] Visibilities = { Private, TeamOnly, Public };

        [Key]
        public Guid BankExerciseId { get; set; } = Guid.NewGuid();

        public Guid OwnerId { get; set; }

        /// <summary>ES: Equipo con el que se comparte cuando la visibilidad es "equipo".</summary>
        public Guid? TeamId { get; set; }

        /// <summary>ES: propulsion | saremas | 2x1 | escenarios.</summary>
        [MaxLength(20)]
        public string ComponentKey { get; set; } = string.Empty;

        [MaxLength(10)]
        public string Code { get; set; } = string.Empty;

        [MaxLength(80)]
        public string Name { get; set; } = string.Empty;

        /// <summary>ES: Qué gana el atleta.</summary>
        [MaxLength(500)]
        public string? Objective { get; set; }

        /// <summary>ES: Pasos o consignas del ejercicio.</summary>
        [MaxLength(2000)]
        public string? Description { get; set; }

        /// <summary>ES: coa | brasil | espana | propio | otro.</summary>
        [MaxLength(30)]
        public string Method { get; set; } = "propio";

        /// <summary>ES: individual,pares,equipos (separados por coma; vacío = todas).</summary>
        [MaxLength(60)]
        public string? Modalities { get; set; }

        /// <summary>ES: BC1,BC2,BC3,BC4 (vacío = todas).</summary>
        [MaxLength(30)]
        public string? Categories { get; set; }

        /// <summary>ES: basico | intermedio | avanzado.</summary>
        [MaxLength(15)]
        public string Level { get; set; } = "intermedio";

        // ── Valores por defecto al agregarlo a un día ──
        public int? DefaultThrows { get; set; }
        public int? ThrowsPerSet { get; set; }

        /// <summary>ES: volumen | aciertos.</summary>
        [MaxLength(10)]
        public string? GoalMode { get; set; }
        public int? MinHitsPerSet { get; set; }
        public int? TargetHits { get; set; }

        [MaxLength(15)]
        public string? Modality { get; set; }
        public int? Box { get; set; }
        [MaxLength(10)]
        public string? Distance { get; set; }
        public double? Meters { get; set; }
        public int? JackX { get; set; }
        public int? JackY { get; set; }

        /// <summary>ES: privado | equipo | publico.</summary>
        [MaxLength(10)]
        public string Visibility { get; set; } = Private;

        /// <summary>ES: Jugada para animar (JSON de PlayScript). Null = animación genérica del componente.</summary>
        public string? PlayJson { get; set; }

        /// <summary>
        /// ES: "{componente}:{código}" cuando la fila guarda la versión editada (back office) de un
        /// ejercicio base del Modelo COA. Null en los ejercicios de los entrenadores.
        /// </summary>
        [MaxLength(40)]
        public string? BaseKey { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
        public DateTime? DeletedAt { get; set; }
    }
}
