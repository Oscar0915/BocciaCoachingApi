namespace BocciaCoaching.Models.DTO.Theory
{
    public sealed class QuestionOptionDto
    {
        public string Id { get; set; } = string.Empty;
        public string Text { get; set; } = string.Empty;

        /// <summary>ES: Solo para el entrenador o en el resultado del atleta.</summary>
        public bool? Correct { get; set; }
    }

    /// <summary>ES: Pregunta del banco (oficial o propia).</summary>
    public sealed class QuestionDto
    {
        public string Id { get; set; } = string.Empty;

        /// <summary>ES: official | mine</summary>
        public string Source { get; set; } = "official";
        public string Type { get; set; } = "single";
        public string Topic { get; set; } = string.Empty;
        public int Difficulty { get; set; } = 1;
        public string? RuleRef { get; set; }
        public string Text { get; set; } = string.Empty;
        public List<QuestionOptionDto> Options { get; set; } = new();
        public string? Explanation { get; set; }
    }

    public sealed class SaveQuestionDto
    {
        public string Type { get; set; } = "single";
        public string Topic { get; set; } = string.Empty;
        public int Difficulty { get; set; } = 1;
        public string? RuleRef { get; set; }
        public string Text { get; set; } = string.Empty;
        public List<QuestionOptionDto> Options { get; set; } = new();
        public string? Explanation { get; set; }
    }

    public sealed class QuestionBankDto
    {
        public List<string> Topics { get; set; } = new();
        public List<QuestionDto> Questions { get; set; } = new();
    }

    public sealed class QuizItemDto
    {
        public Guid? ItemId { get; set; }
        public int Order { get; set; }
        public double Points { get; set; } = 1;
        public string? SourceId { get; set; }
        public string Type { get; set; } = "single";
        public string? Topic { get; set; }
        public string? RuleRef { get; set; }
        public string Text { get; set; } = string.Empty;
        public List<QuestionOptionDto> Options { get; set; } = new();
        public string? Explanation { get; set; }
    }

    public sealed class QuizSummaryDto
    {
        public Guid QuizId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public Guid? TeamId { get; set; }
        public int Questions { get; set; }
        public double MaxScore { get; set; }
        public int PassPercent { get; set; }
        public int Attempts { get; set; }
        public double? AveragePercent { get; set; }
        public int PendingReview { get; set; }
        public int UsedInSessions { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public sealed class QuizDto
    {
        public Guid QuizId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public Guid? TeamId { get; set; }
        public int PassPercent { get; set; } = 70;
        public bool ShuffleQuestions { get; set; }
        public bool ShuffleOptions { get; set; }
        public double MaxScore { get; set; }
        public int Attempts { get; set; }
        public List<QuizItemDto> Items { get; set; } = new();
    }

    public sealed class SaveQuizDto
    {
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public Guid? TeamId { get; set; }
        public int PassPercent { get; set; } = 70;
        public bool ShuffleQuestions { get; set; }
        public bool ShuffleOptions { get; set; }
        public List<QuizItemDto> Items { get; set; } = new();
    }

    /// <summary>ES: Generar un cuestionario al azar desde el banco.</summary>
    public sealed class GenerateQuizDto
    {
        public string? Title { get; set; }
        public Guid? TeamId { get; set; }
        public int Count { get; set; } = 10;
        public List<string> Topics { get; set; } = new();
        public List<string> Types { get; set; } = new();

        /// <summary>ES: 1 básica, 2 media, 3 avanzada; null = todas.</summary>
        public int? Difficulty { get; set; }
        public bool IncludeMine { get; set; } = true;
    }

    public sealed class AttachQuizDto
    {
        public Guid QuizId { get; set; }
        public string? Name { get; set; }
    }

    public sealed class AnswerDto
    {
        public Guid ItemId { get; set; }
        public List<string> Selected { get; set; } = new();
        public string? Text { get; set; }
    }

    public sealed class SubmitQuizDto
    {
        public List<AnswerDto> Answers { get; set; } = new();
    }

    public sealed class AnswerResultDto
    {
        public Guid ItemId { get; set; }
        public int Order { get; set; }
        public string Type { get; set; } = "single";
        public string Text { get; set; } = string.Empty;
        public string? RuleRef { get; set; }
        public List<QuestionOptionDto> Options { get; set; } = new();
        public List<string> Selected { get; set; } = new();
        public string? TextAnswer { get; set; }

        /// <summary>ES: null = abierta sin calificar.</summary>
        public bool? Correct { get; set; }
        public double? Points { get; set; }
        public double MaxPoints { get; set; }
        public string? Explanation { get; set; }
        public string? Feedback { get; set; }
    }

    public sealed class QuizAttemptDto
    {
        public Guid AttemptId { get; set; }
        public Guid QuizId { get; set; }
        public string QuizTitle { get; set; } = string.Empty;
        public Guid AthleteId { get; set; }
        public string? AthleteName { get; set; }
        public Guid? SessionPartId { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public double Score { get; set; }
        public double MaxScore { get; set; }
        public double Percent { get; set; }
        public int PassPercent { get; set; }
        public bool Passed { get; set; }

        /// <summary>ES: submitted | pending_review | graded</summary>
        public string Status { get; set; } = "submitted";
        public List<AnswerResultDto> Answers { get; set; } = new();
    }

    public sealed class GradeItemDto
    {
        public Guid ItemId { get; set; }
        public double Points { get; set; }
        public string? Feedback { get; set; }
    }

    public sealed class GradeAttemptDto
    {
        public List<GradeItemDto> Grades { get; set; } = new();
    }

    /// <summary>ES: Cuestionario para que el atleta lo responda (sin respuestas correctas).</summary>
    public sealed class TakeQuizDto
    {
        public Guid QuizId { get; set; }
        public Guid SessionPartId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int PassPercent { get; set; }
        public double MaxScore { get; set; }
        public List<QuizItemDto> Items { get; set; } = new();

        /// <summary>ES: Si ya lo respondió, su resultado con correcciones y explicaciones.</summary>
        public QuizAttemptDto? Attempt { get; set; }
    }
}
