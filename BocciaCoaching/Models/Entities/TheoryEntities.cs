using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>ES: Pregunta propia de un entrenador sobre el reglamento (el banco oficial vive en el código).</summary>
    [Table("RuleQuestion")]
    public class RuleQuestion
    {
        [Key]
        public Guid RuleQuestionId { get; set; }
        public Guid OwnerId { get; set; }

        /// <summary>ES: single | truefalse | multiple | open</summary>
        [MaxLength(20)]
        public string Type { get; set; } = "single";

        [MaxLength(80)]
        public string Topic { get; set; } = string.Empty;
        public int Difficulty { get; set; } = 1;

        [MaxLength(40)]
        public string? RuleRef { get; set; }

        [Column(TypeName = "text")]
        public string Text { get; set; } = string.Empty;

        /// <summary>ES: Opciones en JSON: [{ id, text, correct }].</summary>
        [Column(TypeName = "text")]
        public string OptionsJson { get; set; } = "[]";

        [Column(TypeName = "text")]
        public string? Explanation { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    /// <summary>ES: Cuestionario teórico armado por el entrenador.</summary>
    [Table("Quiz")]
    public class Quiz
    {
        [Key]
        public Guid QuizId { get; set; }
        public Guid CoachId { get; set; }
        public Guid? TeamId { get; set; }

        [MaxLength(150)]
        public string Title { get; set; } = string.Empty;

        [MaxLength(1000)]
        public string? Description { get; set; }

        /// <summary>ES: Porcentaje para aprobar.</summary>
        public int PassPercent { get; set; } = 70;
        public bool ShuffleQuestions { get; set; }
        public bool ShuffleOptions { get; set; }
        public bool IsArchived { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        public ICollection<QuizItem> Items { get; set; } = new List<QuizItem>();
    }

    /// <summary>
    /// ES: Pregunta dentro de un cuestionario. Guarda una copia de la pregunta (del banco o propia)
    /// para que los intentos respondidos no cambien si luego se edita el banco.
    /// </summary>
    [Table("QuizItem")]
    public class QuizItem
    {
        [Key]
        public Guid QuizItemId { get; set; }
        public Guid QuizId { get; set; }

        [ForeignKey(nameof(QuizId))]
        public Quiz? Quiz { get; set; }

        public int Order { get; set; }
        public double Points { get; set; } = 1;

        /// <summary>ES: Origen: "wb-###" (banco oficial) o el Guid de una pregunta propia.</summary>
        [MaxLength(60)]
        public string? SourceId { get; set; }

        [MaxLength(20)]
        public string Type { get; set; } = "single";

        [MaxLength(80)]
        public string? Topic { get; set; }

        [MaxLength(40)]
        public string? RuleRef { get; set; }

        [Column(TypeName = "text")]
        public string Text { get; set; } = string.Empty;

        [Column(TypeName = "text")]
        public string OptionsJson { get; set; } = "[]";

        [Column(TypeName = "text")]
        public string? Explanation { get; set; }
    }

    /// <summary>ES: Respuestas de un atleta a un cuestionario (normalmente dentro de un bloque teórico de una sesión).</summary>
    [Table("QuizAttempt")]
    public class QuizAttempt
    {
        [Key]
        public Guid QuizAttemptId { get; set; }
        public Guid QuizId { get; set; }
        public Guid AthleteId { get; set; }
        public Guid? SessionPartId { get; set; }
        public DateTime StartedAt { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public double Score { get; set; }
        public double MaxScore { get; set; }
        public double Percent { get; set; }

        /// <summary>ES: submitted | pending_review (hay preguntas abiertas sin calificar) | graded</summary>
        [MaxLength(20)]
        public string Status { get; set; } = "submitted";

        /// <summary>ES: Respuestas en JSON: [{ itemId, selected, text, points, correct, feedback }].</summary>
        [Column(TypeName = "text")]
        public string AnswersJson { get; set; } = "[]";

        public Guid? GradedById { get; set; }
        public DateTime? GradedAt { get; set; }
    }
}
