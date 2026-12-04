using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Theory;
using BocciaCoaching.Services.Theory;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: Entrenamiento teórico (entrenador): banco de preguntas del reglamento, cuestionarios,
    /// generación al azar, bloque teórico en sesiones, resultados y calificación.
    /// </summary>
    [Route("api/v1")]
    [Tags("Entrenamiento teórico")]
    [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin)]
    public sealed class TheoryController(ITheoryService service) : ApiControllerBase
    {
        private bool IsAdmin => User.IsInRole(AuthRoles.Admin);

        // ── Banco de preguntas ──
        /// <summary>Banco: preguntas oficiales del reglamento y las propias. <c>source</c>: all | official | mine.</summary>
        [HttpGet("rule-questions")]
        public async Task<ActionResult<ResponseContract<QuestionBankDto>>> Bank(
            [FromQuery] string? topic, [FromQuery] string? type, [FromQuery] string? search, [FromQuery] string? source, CancellationToken ct)
            => FromResult(await service.BankAsync(User.GetUserId(), topic, type, search, source, ct));

        [HttpPost("rule-questions")]
        public async Task<ActionResult<ResponseContract<QuestionDto>>> CreateQuestion(SaveQuestionDto dto, CancellationToken ct)
            => FromResult(await service.CreateQuestionAsync(User.GetUserId(), dto, ct));

        [HttpPut("rule-questions/{id:guid}")]
        public async Task<ActionResult<ResponseContract<QuestionDto>>> UpdateQuestion(Guid id, SaveQuestionDto dto, CancellationToken ct)
            => FromResult(await service.UpdateQuestionAsync(User.GetUserId(), id, dto, ct));

        [HttpDelete("rule-questions/{id:guid}")]
        public async Task<ActionResult<ResponseContract<bool>>> DeleteQuestion(Guid id, CancellationToken ct)
            => FromResult(await service.DeleteQuestionAsync(User.GetUserId(), id, ct));

        // ── Cuestionarios ──
        [HttpGet("quizzes")]
        public async Task<ActionResult<ResponseContract<List<QuizSummaryDto>>>> List([FromQuery] Guid? teamId, CancellationToken ct)
            => FromResult(await service.ListQuizzesAsync(User.GetUserId(), IsAdmin, teamId, ct));

        [HttpGet("quizzes/{id:guid}")]
        public async Task<ActionResult<ResponseContract<QuizDto>>> Get(Guid id, CancellationToken ct)
            => FromResult(await service.GetQuizAsync(User.GetUserId(), IsAdmin, id, ct));

        [HttpPost("quizzes")]
        public async Task<ActionResult<ResponseContract<QuizDto>>> Create(SaveQuizDto dto, CancellationToken ct)
            => FromResult(await service.CreateQuizAsync(User.GetUserId(), dto, ct));

        /// <summary>Genera un cuestionario al azar desde el banco (por temas, tipos y dificultad).</summary>
        [HttpPost("quizzes/generate")]
        public async Task<ActionResult<ResponseContract<QuizDto>>> Generate(GenerateQuizDto dto, CancellationToken ct)
            => FromResult(await service.GenerateQuizAsync(User.GetUserId(), dto, ct));

        [HttpPut("quizzes/{id:guid}")]
        public async Task<ActionResult<ResponseContract<QuizDto>>> Update(Guid id, SaveQuizDto dto, CancellationToken ct)
            => FromResult(await service.UpdateQuizAsync(User.GetUserId(), IsAdmin, id, dto, ct));

        [HttpDelete("quizzes/{id:guid}")]
        public async Task<ActionResult<ResponseContract<bool>>> Delete(Guid id, CancellationToken ct)
            => FromResult(await service.DeleteQuizAsync(User.GetUserId(), IsAdmin, id, ct));

        // ── Sesiones, resultados y calificación ──
        /// <summary>Agrega un bloque teórico con el cuestionario a la sesión.</summary>
        [HttpPost("training-sessions/{sessionId:guid}/theory-blocks")]
        public async Task<ActionResult<ResponseContract<bool>>> Attach(Guid sessionId, AttachQuizDto dto, CancellationToken ct)
            => FromResult(await service.AttachToSessionAsync(User.GetUserId(), IsAdmin, sessionId, dto, ct));

        [HttpGet("quizzes/{id:guid}/attempts")]
        public async Task<ActionResult<ResponseContract<List<QuizAttemptDto>>>> Attempts(Guid id, CancellationToken ct)
            => FromResult(await service.AttemptsAsync(User.GetUserId(), IsAdmin, id, ct));

        [HttpGet("quiz-attempts/{id:guid}")]
        public async Task<ActionResult<ResponseContract<QuizAttemptDto>>> Attempt(Guid id, CancellationToken ct)
            => FromResult(await service.AttemptAsync(User.GetUserId(), IsAdmin, id, ct));

        /// <summary>Califica las preguntas abiertas (y puede ajustar cualquier otra).</summary>
        [HttpPut("quiz-attempts/{id:guid}/grade")]
        public async Task<ActionResult<ResponseContract<QuizAttemptDto>>> Grade(Guid id, GradeAttemptDto dto, CancellationToken ct)
            => FromResult(await service.GradeAsync(User.GetUserId(), IsAdmin, id, dto, ct));
    }

    /// <summary>ES: El atleta responde el cuestionario de un bloque teórico de su sesión.</summary>
    [Route("api/v1/me/theory")]
    [Tags("Entrenamiento teórico")]
    [Authorize]
    public sealed class MyTheoryController(ITheoryService service) : ApiControllerBase
    {
        [HttpGet("parts/{partId:guid}")]
        public async Task<ActionResult<ResponseContract<TakeQuizDto>>> Take(Guid partId, CancellationToken ct)
            => FromResult(await service.TakeAsync(User.GetUserId(), partId, ct));

        [HttpPost("parts/{partId:guid}/submit")]
        public async Task<ActionResult<ResponseContract<QuizAttemptDto>>> Submit(Guid partId, SubmitQuizDto dto, CancellationToken ct)
            => FromResult(await service.SubmitAsync(User.GetUserId(), partId, dto, ct));
    }
}
