using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    [Table("AssessStrength")]
    public class AssessStrength
    {
        /// <summary>
        /// ES:
        /// EN: 
        /// </summary>
        [Key]
        public Guid AssessStrengthId { get; set; }

        /// <summary>
        /// ES:
        /// EN: 
        /// </summary>
        public DateTime EvaluationDate { get; set; }
        /// <summary>
        /// ES:
        /// EN: 
        /// </summary>
        public string? Description { get; set; }
        /// <summary>
        /// ES:
        /// EN: 
        /// </summary>
        public string? State { get; set; }

        public Guid TeamId { get; set; }

        public Team? Team { get; set; }

        // Relation to the coach (User) who created the assessment
        /// <summary>
        /// ES: I'd del entrenador que creó la prueba
        /// EN: I'd of the coach who created the assessment
        /// </summary>
        public Guid CoachId { get; set; }

        /// <summary>
        /// ES: Navegación al usuario (entrenador) que crea la prueba
        /// EN: Navigation to the user (coach) who created the assessment
        /// </summary>
        [ForeignKey("CoachId")]
        public User? Coach { get; set; }

        // Timestamps
        /// <summary>ES: Modalidad de mano: una | ambas (null = una mano, evaluaciones anteriores).</summary>
        [System.ComponentModel.DataAnnotations.MaxLength(10)]
        public string? HandMode { get; set; }

        /// <summary>ES: Mano de la evaluación cuando es con una sola: derecha | izquierda.</summary>
        [System.ComponentModel.DataAnnotations.MaxLength(10)]
        public string? Hand { get; set; }

        /// <summary>ES: Origen: null = hecha en la app; "excel" = cargada desde una planilla hecha a mano.</summary>
        [System.ComponentModel.DataAnnotations.MaxLength(20)]
        public string? Source { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
