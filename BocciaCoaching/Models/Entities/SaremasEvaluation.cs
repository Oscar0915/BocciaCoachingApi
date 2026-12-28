using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    [Table("SaremasEvaluation")]
    public class SaremasEvaluation
    {
        [Key]
        public Guid SaremasEvaluationId { get; set; }

        public string? Description { get; set; }

        public Guid TeamId { get; set; }
        public Team? Team { get; set; }

        public Guid CoachId { get; set; }

        [ForeignKey("CoachId")]
        public User? Coach { get; set; }

        public DateTime EvaluationDate { get; set; }

        /// <summary>
        /// Estado: Active, Completed, Cancelled
        /// </summary>
        public string? State { get; set; }

        /// <summary>
        /// Puntaje total (calculado al completar, máx 140)
        /// </summary>
        public int? TotalScore { get; set; }

        /// <summary>
        /// Promedio por tiro (calculado)
        /// </summary>
        public double? AverageScore { get; set; }

        /// <summary>ES: Modalidad de mano: una | ambas (dos lanzamientos por zona) | elegir (la mano se elige en cada lanzamiento) (null = una mano, evaluaciones anteriores).</summary>
        [System.ComponentModel.DataAnnotations.MaxLength(10)]
        public string? HandMode { get; set; }

        /// <summary>ES: Mano de la evaluación cuando es con una sola: derecha | izquierda.</summary>
        [System.ComponentModel.DataAnnotations.MaxLength(10)]
        public string? Hand { get; set; }

        /// <summary>ES: Prueba diseñada con la que se hizo (null = estándar o evaluación anterior).</summary>
        public Guid? TemplateId { get; set; }

        [System.ComponentModel.DataAnnotations.MaxLength(120)]
        public string? TemplateName { get; set; }

        /// <summary>ES: Copia del diseño (lanzamientos + rúbricas) al iniciar. null = 28 estándar.</summary>
        [Column(TypeName = "text")]
        public string? PlanJson { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        // Navigation properties
        public ICollection<SaremasAthleteEvaluation> Athletes { get; set; } = new List<SaremasAthleteEvaluation>();
        public ICollection<SaremasThrow> Throws { get; set; } = new List<SaremasThrow>();
    }
}

