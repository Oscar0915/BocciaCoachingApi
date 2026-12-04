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

        /// <summary>Secciones de esta parte</summary>
        public ICollection<SessionSection> Sections { get; set; } = new List<SessionSection>();
    }
}

