using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    [Table("SessionPart")]
    public class SessionPart
    {
        [Key]
        public Guid SessionPartId { get; set; }

        public Guid TrainingSessionId { get; set; }

        [ForeignKey("TrainingSessionId")]
        public TrainingSession? TrainingSession { get; set; }

        /// <summary>Nombre de la parte: Propulsion, Saremas, 2x1, Escenarios de juego</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>Orden de la parte (1-4)</summary>
        public int Order { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        /// <summary>ES: Bloque teórico: cuestionario del reglamento que el atleta responde en la sesión.</summary>
        public Guid? QuizId { get; set; }

        /// <summary>ES: RPE (0-10) que reporta el atleta al terminar el bloque.</summary>
        public int? AthleteRpe { get; set; }
        public DateTime? RpeAt { get; set; }

        /// <summary>ES: Foto de evidencia del bloque (ruta en el almacenamiento).</summary>
        [System.ComponentModel.DataAnnotations.MaxLength(500)]
        public string? PhotoEvidence { get; set; }

        /// <summary>ES: Autoevaluación del atleta al terminar el bloque: cómo le salió (1 mal - 5 excelente).</summary>
        public int? AthleteScore { get; set; }

        /// <summary>ES: Orden en que el atleta hace el bloque hoy (lo puede cambiar; null = el del plan).</summary>
        public int? PlayOrder { get; set; }

        /// <summary>ES: Calificación del entrenador del bloque: RPE observado (0-10), calidad de ejecución (1-5) y nota.</summary>
        public int? CoachRpe { get; set; }
        public int? CoachScore { get; set; }
        [System.ComponentModel.DataAnnotations.MaxLength(500)]
        public string? CoachNote { get; set; }
        public DateTime? CoachRatedAt { get; set; }
        public Guid? CoachRatedById { get; set; }

        /// <summary>Secciones de esta parte</summary>
        public ICollection<SessionSection> Sections { get; set; } = new List<SessionSection>();
    }
}

