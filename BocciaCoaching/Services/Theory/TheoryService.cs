using System.Text.Json;
using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Theory;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Theory
{
    /// <summary>
    /// ES: Entrenamiento teórico sobre el reglamento: banco de preguntas (oficial + propias),
    /// cuestionarios armados por el entrenador (a mano o generados al azar), bloque teórico dentro
    /// de una sesión, respuestas del atleta con calificación automática y calificación manual de las
    /// preguntas abiertas.
    /// </summary>
    public interface ITheoryService
    {
        Task<ResponseContract<QuestionBankDto>> BankAsync(Guid userId, string? topic, string? type, string? search, string? source, CancellationToken ct = default);
        Task<ResponseContract<QuestionDto>> CreateQuestionAsync(Guid userId, SaveQuestionDto dto, CancellationToken ct = default);
        Task<ResponseContract<QuestionDto>> UpdateQuestionAsync(Guid userId, Guid id, SaveQuestionDto dto, CancellationToken ct = default);
        Task<ResponseContract<bool>> DeleteQuestionAsync(Guid userId, Guid id, CancellationToken ct = default);

        Task<ResponseContract<List<QuizSummaryDto>>> ListQuizzesAsync(Guid userId, bool isAdmin, Guid? teamId, CancellationToken ct = default);
        Task<ResponseContract<QuizDto>> GetQuizAsync(Guid userId, bool isAdmin, Guid id, CancellationToken ct = default);
        Task<ResponseContract<QuizDto>> CreateQuizAsync(Guid userId, SaveQuizDto dto, CancellationToken ct = default);
        Task<ResponseContract<QuizDto>> UpdateQuizAsync(Guid userId, bool isAdmin, Guid id, SaveQuizDto dto, CancellationToken ct = default);
        Task<ResponseContract<bool>> DeleteQuizAsync(Guid userId, bool isAdmin, Guid id, CancellationToken ct = default);
        Task<ResponseContract<QuizDto>> GenerateQuizAsync(Guid userId, GenerateQuizDto dto, CancellationToken ct = default);

        Task<ResponseContract<bool>> AttachToSessionAsync(Guid userId, bool isAdmin, Guid sessionId, AttachQuizDto dto, CancellationToken ct = default);
        Task<ResponseContract<List<QuizAttemptDto>>> AttemptsAsync(Guid userId, bool isAdmin, Guid quizId, CancellationToken ct = default);
        Task<ResponseContract<QuizAttemptDto>> AttemptAsync(Guid userId, bool isAdmin, Guid attemptId, CancellationToken ct = default);
        Task<ResponseContract<QuizAttemptDto>> GradeAsync(Guid userId, bool isAdmin, Guid attemptId, GradeAttemptDto dto, CancellationToken ct = default);

        Task<ResponseContract<TakeQuizDto>> TakeAsync(Guid athleteId, Guid sessionPartId, CancellationToken ct = default);
        Task<ResponseContract<QuizAttemptDto>> SubmitAsync(Guid athleteId, Guid sessionPartId, SubmitQuizDto dto, CancellationToken ct = default);
    }

    public sealed class TheoryService(ApplicationDbContext context, INotifier notifier, ILogger<TheoryService> logger) : ITheoryService
    {
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
        private static readonly string[] Types = { RuleQuestionBank.Single, RuleQuestionBank.TrueFalse, RuleQuestionBank.Multiple, RuleQuestionBank.Open };

        private sealed record StoredOption(string Id, string Text, bool Correct);

        private sealed class StoredAnswer
        {
            public Guid ItemId { get; set; }
            public List<string> Selected { get; set; } = new();
            public string? Text { get; set; }
            public double? Points { get; set; }
            public bool? Correct { get; set; }
            public string? Feedback { get; set; }
        }

        // ══════════════════════════════════════════════════════════════
        // BANCO DE PREGUNTAS
        // ══════════════════════════════════════════════════════════════

        public async Task<ResponseContract<QuestionBankDto>> BankAsync(
            Guid userId, string? topic, string? type, string? search, string? source, CancellationToken ct = default)
        {
            var list = new List<QuestionDto>();
            var src = (source ?? "all").Trim().ToLowerInvariant();
            if (src is "all" or "official")
            {
                list.AddRange(RuleQuestionBank.All.Select(Official));
                // Preguntas oficiales agregadas desde el back office (OwnerId vacío): las ven todos.
                var officials = await context.RuleQuestions.AsNoTracking()
                    .Where(q => q.OwnerId == Guid.Empty)
                    .OrderByDescending(q => q.CreatedAt)
                    .ToListAsync(ct);
                list.AddRange(officials.Select(OfficialDb));
            }
            if (src is "all" or "mine")
            {
                var mine = await context.RuleQuestions.AsNoTracking()
                    .Where(q => q.OwnerId == userId)
                    .OrderByDescending(q => q.CreatedAt)
                    .ToListAsync(ct);
                list.AddRange(mine.Select(Mine));
            }

            if (!string.IsNullOrWhiteSpace(topic)) list = list.Where(q => q.Topic == topic).ToList();
            if (!string.IsNullOrWhiteSpace(type)) list = list.Where(q => q.Type == type).ToList();
            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = Fold(search);
                list = list.Where(q => Fold(q.Text).Contains(s) || Fold(q.RuleRef ?? "").Contains(s) ||
                                       q.Options.Any(o => Fold(o.Text).Contains(s))).ToList();
            }

            var topics = RuleQuestionBank.Topics.ToList();
            topics.AddRange(list.Select(q => q.Topic).Where(t => !string.IsNullOrWhiteSpace(t) && !topics.Contains(t)).Distinct());
            return ResponseContract<QuestionBankDto>.Ok(new QuestionBankDto { Topics = topics, Questions = list });
        }

        public async Task<ResponseContract<QuestionDto>> CreateQuestionAsync(Guid userId, SaveQuestionDto dto, CancellationToken ct = default)
        {
            var (options, error) = ValidateQuestion(dto.Type, dto.Text, dto.Options);
            if (error != null) return ResponseContract<QuestionDto>.Invalid(error);
            var q = new RuleQuestion
            {
                RuleQuestionId = Guid.NewGuid(),
                OwnerId = userId,
                Type = dto.Type,
                Topic = string.IsNullOrWhiteSpace(dto.Topic) ? "Mis preguntas" : dto.Topic.Trim(),
                Difficulty = Math.Clamp(dto.Difficulty, 1, 3),
                RuleRef = Clean(dto.RuleRef, 40),
                Text = dto.Text.Trim(),
                OptionsJson = JsonSerializer.Serialize(options, Json),
                Explanation = Clean(dto.Explanation, 4000),
                CreatedAt = DateTime.UtcNow,
            };
            context.RuleQuestions.Add(q);
            await context.SaveChangesAsync(ct);
            return ResponseContract<QuestionDto>.Ok(Mine(q), "Pregunta guardada en tu banco");
        }

        public async Task<ResponseContract<QuestionDto>> UpdateQuestionAsync(Guid userId, Guid id, SaveQuestionDto dto, CancellationToken ct = default)
        {
            var q = await context.RuleQuestions.FirstOrDefaultAsync(x => x.RuleQuestionId == id && x.OwnerId == userId, ct);
            if (q is null) return ResponseContract<QuestionDto>.NotFound("La pregunta no existe o no es tuya.");
            var (options, error) = ValidateQuestion(dto.Type, dto.Text, dto.Options);
            if (error != null) return ResponseContract<QuestionDto>.Invalid(error);
            q.Type = dto.Type;
            q.Topic = string.IsNullOrWhiteSpace(dto.Topic) ? "Mis preguntas" : dto.Topic.Trim();
            q.Difficulty = Math.Clamp(dto.Difficulty, 1, 3);
            q.RuleRef = Clean(dto.RuleRef, 40);
            q.Text = dto.Text.Trim();
            q.OptionsJson = JsonSerializer.Serialize(options, Json);
            q.Explanation = Clean(dto.Explanation, 4000);
            q.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            return ResponseContract<QuestionDto>.Ok(Mine(q), "Pregunta actualizada");
        }

        public async Task<ResponseContract<bool>> DeleteQuestionAsync(Guid userId, Guid id, CancellationToken ct = default)
        {
            var q = await context.RuleQuestions.FirstOrDefaultAsync(x => x.RuleQuestionId == id && x.OwnerId == userId, ct);
            if (q is null) return ResponseContract<bool>.NotFound("La pregunta no existe o no es tuya.");
            context.RuleQuestions.Remove(q);
            await context.SaveChangesAsync(ct);
            return ResponseContract<bool>.Ok(true, "Pregunta eliminada (los cuestionarios que la usan conservan su copia)");
        }

        // ══════════════════════════════════════════════════════════════
        // CUESTIONARIOS
        // ══════════════════════════════════════════════════════════════

        public async Task<ResponseContract<List<QuizSummaryDto>>> ListQuizzesAsync(Guid userId, bool isAdmin, Guid? teamId, CancellationToken ct = default)
        {
            var q = context.Quizzes.AsNoTracking().Where(x => !x.IsArchived && (isAdmin || x.CoachId == userId));
            if (teamId is { } t) q = q.Where(x => x.TeamId == t || x.TeamId == null);
            var quizzes = await q
                .OrderByDescending(x => x.UpdatedAt ?? x.CreatedAt)
                .Select(x => new
                {
                    x.QuizId, x.Title, x.Description, x.TeamId, x.PassPercent, x.UpdatedAt, x.CreatedAt,
                    Questions = x.Items.Count,
                    Max = x.Items.Sum(i => (double?)i.Points) ?? 0,
                })
                .ToListAsync(ct);
            var ids = quizzes.Select(x => x.QuizId).ToList();
            var attempts = await context.QuizAttempts.AsNoTracking()
                .Where(a => ids.Contains(a.QuizId) && a.SubmittedAt != null)
                .GroupBy(a => a.QuizId)
                .Select(g => new { g.Key, Count = g.Count(), Avg = g.Average(a => a.Percent), Pending = g.Count(a => a.Status == "pending_review") })
                .ToListAsync(ct);
            var used = await context.SessionParts.AsNoTracking()
                .Where(p => p.QuizId != null && ids.Contains(p.QuizId.Value))
                .GroupBy(p => p.QuizId!.Value)
                .Select(g => new { g.Key, Count = g.Count() })
                .ToListAsync(ct);

            return ResponseContract<List<QuizSummaryDto>>.Ok(quizzes.Select(x =>
            {
                var a = attempts.FirstOrDefault(y => y.Key == x.QuizId);
                return new QuizSummaryDto
                {
                    QuizId = x.QuizId,
                    Title = x.Title,
                    Description = x.Description,
                    TeamId = x.TeamId,
                    Questions = x.Questions,
                    MaxScore = x.Max,
                    PassPercent = x.PassPercent,
                    Attempts = a?.Count ?? 0,
                    AveragePercent = a is null ? null : Math.Round(a.Avg, 1),
                    PendingReview = a?.Pending ?? 0,
                    UsedInSessions = used.FirstOrDefault(u => u.Key == x.QuizId)?.Count ?? 0,
                    UpdatedAt = x.UpdatedAt ?? x.CreatedAt,
                };
            }).ToList());
        }

        public async Task<ResponseContract<QuizDto>> GetQuizAsync(Guid userId, bool isAdmin, Guid id, CancellationToken ct = default)
        {
            var quiz = await LoadQuizAsync(id, ct);
            if (quiz is null || (!isAdmin && quiz.CoachId != userId))
                return ResponseContract<QuizDto>.NotFound("El cuestionario no existe o no es tuyo.");
            return ResponseContract<QuizDto>.Ok(await ToDtoAsync(quiz, ct));
        }

        public async Task<ResponseContract<QuizDto>> CreateQuizAsync(Guid userId, SaveQuizDto dto, CancellationToken ct = default)
        {
            var error = ValidateQuiz(dto);
            if (error != null) return ResponseContract<QuizDto>.Invalid(error);
            var quiz = new Quiz
            {
                QuizId = Guid.NewGuid(),
                CoachId = userId,
                CreatedAt = DateTime.UtcNow,
            };
            Apply(quiz, dto);
            context.Quizzes.Add(quiz);
            foreach (var item in BuildItems(quiz.QuizId, dto.Items)) context.QuizItems.Add(item);
            await context.SaveChangesAsync(ct);
            return ResponseContract<QuizDto>.Ok(await ToDtoAsync((await LoadQuizAsync(quiz.QuizId, ct))!, ct), "Cuestionario creado");
        }

        public async Task<ResponseContract<QuizDto>> UpdateQuizAsync(Guid userId, bool isAdmin, Guid id, SaveQuizDto dto, CancellationToken ct = default)
        {
            var quiz = await context.Quizzes.Include(q => q.Items).FirstOrDefaultAsync(q => q.QuizId == id && !q.IsArchived, ct);
            if (quiz is null || (!isAdmin && quiz.CoachId != userId))
                return ResponseContract<QuizDto>.NotFound("El cuestionario no existe o no es tuyo.");
            var error = ValidateQuiz(dto);
            if (error != null) return ResponseContract<QuizDto>.Invalid(error);

            Apply(quiz, dto);
            quiz.UpdatedAt = DateTime.UtcNow;
            // Se reemplazan las preguntas, conservando el id de las que siguen (los intentos guardan respuestas por id).
            var keep = dto.Items.Where(i => i.ItemId != null).Select(i => i.ItemId!.Value).ToHashSet();
            foreach (var old in quiz.Items.Where(i => !keep.Contains(i.QuizItemId)).ToList())
                context.QuizItems.Remove(old);
            var order = 1;
            foreach (var i in dto.Items)
            {
                var existing = i.ItemId is { } iid ? quiz.Items.FirstOrDefault(x => x.QuizItemId == iid) : null;
                if (existing is null)
                {
                    var item = BuildItem(quiz.QuizId, i, order++);
                    context.QuizItems.Add(item);
                }
                else
                {
                    Fill(existing, i, order++);
                }
            }
            await context.SaveChangesAsync(ct);
            return ResponseContract<QuizDto>.Ok(await ToDtoAsync((await LoadQuizAsync(id, ct))!, ct), "Cuestionario guardado");
        }

        public async Task<ResponseContract<bool>> DeleteQuizAsync(Guid userId, bool isAdmin, Guid id, CancellationToken ct = default)
        {
            var quiz = await context.Quizzes.FirstOrDefaultAsync(q => q.QuizId == id, ct);
            if (quiz is null || (!isAdmin && quiz.CoachId != userId))
                return ResponseContract<bool>.NotFound("El cuestionario no existe o no es tuyo.");
            // Se archiva: las sesiones y los intentos que lo usan siguen teniendo sus datos.
            quiz.IsArchived = true;
            quiz.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            return ResponseContract<bool>.Ok(true, "Cuestionario eliminado");
        }

        public async Task<ResponseContract<QuizDto>> GenerateQuizAsync(Guid userId, GenerateQuizDto dto, CancellationToken ct = default)
        {
            var count = Math.Clamp(dto.Count, 1, 60);
            var pool = new List<QuestionDto>(RuleQuestionBank.All.Select(Official));
            pool.AddRange((await context.RuleQuestions.AsNoTracking().Where(q => q.OwnerId == Guid.Empty).ToListAsync(ct)).Select(OfficialDb));
            if (dto.IncludeMine)
                pool.AddRange((await context.RuleQuestions.AsNoTracking().Where(q => q.OwnerId == userId).ToListAsync(ct)).Select(Mine));
            if (dto.Topics.Count > 0) pool = pool.Where(q => dto.Topics.Contains(q.Topic)).ToList();
            if (dto.Types.Count > 0) pool = pool.Where(q => dto.Types.Contains(q.Type)).ToList();
            if (dto.Difficulty is { } d) pool = pool.Where(q => q.Difficulty == d).ToList();
            if (pool.Count == 0)
                return ResponseContract<QuizDto>.Invalid("No hay preguntas con esos filtros. Prueba con más temas o tipos.");

            // Al azar, repartiendo entre temas para que no salgan todas del mismo.
            var rnd = Random.Shared;
            var picked = pool.GroupBy(q => q.Topic)
                .Select(g => new Queue<QuestionDto>(g.OrderBy(_ => rnd.Next())))
                .OrderBy(_ => rnd.Next())
                .ToList();
            var chosen = new List<QuestionDto>();
            while (chosen.Count < count && picked.Any(q => q.Count > 0))
                foreach (var q in picked.Where(q => q.Count > 0))
                {
                    if (chosen.Count >= count) break;
                    chosen.Add(q.Dequeue());
                }

            var save = new SaveQuizDto
            {
                Title = string.IsNullOrWhiteSpace(dto.Title)
                    ? $"Reglamento · {(dto.Topics.Count == 1 ? dto.Topics[0] : "Repaso general")}"
                    : dto.Title!.Trim(),
                Description = "Generado desde el banco del reglamento World Boccia 2025-2028.",
                TeamId = dto.TeamId,
                PassPercent = 70,
                Items = chosen.Select(q => new QuizItemDto
                {
                    SourceId = q.Id,
                    Points = q.Type == RuleQuestionBank.Open ? 2 : 1,
                    Type = q.Type,
                    Topic = q.Topic,
                    RuleRef = q.RuleRef,
                    Text = q.Text,
                    Options = q.Options,
                    Explanation = q.Explanation,
                }).ToList(),
            };
            var created = await CreateQuizAsync(userId, save, ct);
            if (created.Success) created.Message = $"Cuestionario generado con {chosen.Count} preguntas";
            return created;
        }

        // ══════════════════════════════════════════════════════════════
        // BLOQUE TEÓRICO EN UNA SESIÓN
        // ══════════════════════════════════════════════════════════════

        public async Task<ResponseContract<bool>> AttachToSessionAsync(Guid userId, bool isAdmin, Guid sessionId, AttachQuizDto dto, CancellationToken ct = default)
        {
            var session = await context.TrainingSessions
                .Include(s => s.Microcycle!).ThenInclude(m => m.Macrocycle)
                .Include(s => s.Parts)
                .FirstOrDefaultAsync(s => s.TrainingSessionId == sessionId, ct);
            if (session is null) return ResponseContract<bool>.NotFound("La sesión no existe.");
            var macro = session.Microcycle?.Macrocycle;
            if (!isAdmin && !await CanManageAsync(userId, macro, ct))
                return ResponseContract<bool>.Forbidden("Solo el entrenador del atleta puede agregar bloques.");
            if (Norm(session.Status) is "terminada" or "finalizada")
                return ResponseContract<bool>.Invalid("La sesión ya terminó.");

            var quiz = await context.Quizzes.Include(q => q.Items).FirstOrDefaultAsync(q => q.QuizId == dto.QuizId && !q.IsArchived, ct);
            if (quiz is null || (!isAdmin && quiz.CoachId != userId))
                return ResponseContract<bool>.NotFound("El cuestionario no existe o no es tuyo.");
            if (quiz.Items.Count == 0) return ResponseContract<bool>.Invalid("El cuestionario no tiene preguntas.");
            if (session.Parts.Any(p => p.QuizId == quiz.QuizId))
                return ResponseContract<bool>.Invalid("Este cuestionario ya está en la sesión.");

            var part = new SessionPart
            {
                SessionPartId = Guid.NewGuid(),
                TrainingSessionId = session.TrainingSessionId,
                Name = Clean(dto.Name, 80) ?? $"Teórico · {quiz.Title}",
                Order = (session.Parts.Count == 0 ? 0 : session.Parts.Max(p => p.Order)) + 1,
                CreatedAt = DateTime.Now,
                QuizId = quiz.QuizId,
            };
            context.SessionParts.Add(part);
            // Una "tanda" que representa el cuestionario en el modo entrenar del atleta.
            context.SessionSections.Add(new SessionSection
            {
                SessionSectionId = Guid.NewGuid(),
                SessionPartId = part.SessionPartId,
                Name = $"Cuestionario · {quiz.Title}",
                NumberOfThrows = 0,
                Status = "pendiente",
                IsOwnDiagonal = true,
                Observation = $"{quiz.Items.Count} preguntas del reglamento",
                CreatedAt = DateTime.Now,
            });
            await context.SaveChangesAsync(ct);
            return ResponseContract<bool>.Ok(true, $"Bloque teórico agregado: {quiz.Title}");
        }

        // ══════════════════════════════════════════════════════════════
        // RESULTADOS Y CALIFICACIÓN
        // ══════════════════════════════════════════════════════════════

        public async Task<ResponseContract<List<QuizAttemptDto>>> AttemptsAsync(Guid userId, bool isAdmin, Guid quizId, CancellationToken ct = default)
        {
            var quiz = await LoadQuizAsync(quizId, ct);
            if (quiz is null || (!isAdmin && quiz.CoachId != userId))
                return ResponseContract<List<QuizAttemptDto>>.NotFound("El cuestionario no existe o no es tuyo.");
            var attempts = await context.QuizAttempts.AsNoTracking()
                .Where(a => a.QuizId == quizId && a.SubmittedAt != null)
                .OrderByDescending(a => a.SubmittedAt)
                .ToListAsync(ct);
            var names = await NamesAsync(attempts.Select(a => a.AthleteId), ct);
            return ResponseContract<List<QuizAttemptDto>>.Ok(attempts
                .Select(a => ToDto(a, quiz, names.GetValueOrDefault(a.AthleteId), withAnswers: false))
                .ToList());
        }

        public async Task<ResponseContract<QuizAttemptDto>> AttemptAsync(Guid userId, bool isAdmin, Guid attemptId, CancellationToken ct = default)
        {
            var a = await context.QuizAttempts.AsNoTracking().FirstOrDefaultAsync(x => x.QuizAttemptId == attemptId, ct);
            if (a is null) return ResponseContract<QuizAttemptDto>.NotFound("El intento no existe.");
            var quiz = await LoadQuizAsync(a.QuizId, ct);
            if (quiz is null || (!isAdmin && quiz.CoachId != userId && a.AthleteId != userId))
                return ResponseContract<QuizAttemptDto>.NotFound("El intento no existe.");
            var names = await NamesAsync(new[] { a.AthleteId }, ct);
            return ResponseContract<QuizAttemptDto>.Ok(ToDto(a, quiz, names.GetValueOrDefault(a.AthleteId), withAnswers: true));
        }

        public async Task<ResponseContract<QuizAttemptDto>> GradeAsync(Guid userId, bool isAdmin, Guid attemptId, GradeAttemptDto dto, CancellationToken ct = default)
        {
            var a = await context.QuizAttempts.FirstOrDefaultAsync(x => x.QuizAttemptId == attemptId, ct);
            if (a is null) return ResponseContract<QuizAttemptDto>.NotFound("El intento no existe.");
            var quiz = await LoadQuizAsync(a.QuizId, ct);
            if (quiz is null || (!isAdmin && quiz.CoachId != userId))
                return ResponseContract<QuizAttemptDto>.Forbidden("Solo el entrenador del cuestionario puede calificar.");

            var answers = Answers(a);
            foreach (var g in dto.Grades)
            {
                var item = quiz.Items.FirstOrDefault(i => i.QuizItemId == g.ItemId);
                if (item is null) continue;
                if (g.Points < 0 || g.Points > item.Points)
                    return ResponseContract<QuizAttemptDto>.Invalid($"La pregunta {item.Order} vale máximo {item.Points} puntos.");
                var ans = answers.FirstOrDefault(x => x.ItemId == g.ItemId);
                if (ans is null) answers.Add(ans = new StoredAnswer { ItemId = g.ItemId });
                ans.Points = Math.Round(g.Points, 2);
                ans.Correct = g.Points >= item.Points;
                ans.Feedback = Clean(g.Feedback, 1000);
            }
            Recalculate(a, quiz, answers);
            a.GradedById = userId;
            a.GradedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);

            if (a.Status == "graded")
                await notifier.NotifyAsync(a.AthleteId, userId, NotificationKinds.Evaluation,
                    "Tu cuestionario fue calificado",
                    $"{quiz.Title}: obtuviste {Math.Round(a.Percent)} % ({FormatScore(a.Score)} de {FormatScore(a.MaxScore)} puntos).",
                    a.QuizAttemptId, ct,
                    a.SessionPartId is { } partId ? NotificationTargets.QuizPart(partId) : NotificationTargets.AthleteTraining);

            var names = await NamesAsync(new[] { a.AthleteId }, ct);
            return ResponseContract<QuizAttemptDto>.Ok(ToDto(a, quiz, names.GetValueOrDefault(a.AthleteId), withAnswers: true), "Calificación guardada");
        }

        // ══════════════════════════════════════════════════════════════
        // ATLETA: RESPONDER
        // ══════════════════════════════════════════════════════════════

        public async Task<ResponseContract<TakeQuizDto>> TakeAsync(Guid athleteId, Guid sessionPartId, CancellationToken ct = default)
        {
            var (part, quiz, error) = await AthletePartAsync(athleteId, sessionPartId, ct);
            if (error != null) return ResponseContract<TakeQuizDto>.NotFound(error);

            var attempt = await context.QuizAttempts.AsNoTracking()
                .Where(a => a.AthleteId == athleteId && a.SessionPartId == sessionPartId && a.SubmittedAt != null)
                .OrderByDescending(a => a.SubmittedAt)
                .FirstOrDefaultAsync(ct);

            var items = quiz!.Items.OrderBy(i => i.Order).ToList();
            if (quiz.ShuffleQuestions && attempt is null)
            {
                // Orden estable por atleta: el mismo atleta ve siempre el mismo orden.
                var seed = HashCode.Combine(athleteId, sessionPartId);
                var rnd = new Random(seed);
                items = items.OrderBy(_ => rnd.Next()).ToList();
            }

            return ResponseContract<TakeQuizDto>.Ok(new TakeQuizDto
            {
                QuizId = quiz.QuizId,
                SessionPartId = part!.SessionPartId,
                Title = quiz.Title,
                Description = quiz.Description,
                PassPercent = quiz.PassPercent,
                MaxScore = quiz.Items.Sum(i => i.Points),
                Items = items.Select((i, idx) =>
                {
                    var opts = Options(i.OptionsJson).Select(o => new QuestionOptionDto { Id = o.Id, Text = o.Text }).ToList();
                    if (quiz.ShuffleOptions && i.Type != RuleQuestionBank.TrueFalse)
                    {
                        var rnd = new Random(HashCode.Combine(athleteId, i.QuizItemId));
                        opts = opts.OrderBy(_ => rnd.Next()).ToList();
                    }
                    return new QuizItemDto
                    {
                        ItemId = i.QuizItemId,
                        Order = idx + 1,
                        Points = i.Points,
                        Type = i.Type,
                        Topic = i.Topic,
                        Text = i.Text,
                        Options = opts,
                    };
                }).ToList(),
                Attempt = attempt is null ? null : ToDto(attempt, quiz, null, withAnswers: true),
            });
        }

        public async Task<ResponseContract<QuizAttemptDto>> SubmitAsync(Guid athleteId, Guid sessionPartId, SubmitQuizDto dto, CancellationToken ct = default)
        {
            var (part, quiz, error) = await AthletePartAsync(athleteId, sessionPartId, ct);
            if (error != null) return ResponseContract<QuizAttemptDto>.NotFound(error);
            var session = part!.TrainingSession!;
            if (Norm(session.Status) is "cancelada")
                return ResponseContract<QuizAttemptDto>.Invalid("La sesión fue cancelada.");

            var already = await context.QuizAttempts.AnyAsync(a =>
                a.AthleteId == athleteId && a.SessionPartId == sessionPartId && a.SubmittedAt != null, ct);
            if (already) return ResponseContract<QuizAttemptDto>.Invalid("Ya respondiste este cuestionario.");

            var answers = new List<StoredAnswer>();
            foreach (var item in quiz!.Items)
            {
                var given = dto.Answers.FirstOrDefault(x => x.ItemId == item.QuizItemId);
                var ans = new StoredAnswer
                {
                    ItemId = item.QuizItemId,
                    Selected = given?.Selected?.Distinct().ToList() ?? new List<string>(),
                    Text = Clean(given?.Text, 4000),
                };
                Grade(item, ans);
                answers.Add(ans);
            }

            var attempt = new QuizAttempt
            {
                QuizAttemptId = Guid.NewGuid(),
                QuizId = quiz.QuizId,
                AthleteId = athleteId,
                SessionPartId = sessionPartId,
                StartedAt = DateTime.UtcNow,
                SubmittedAt = DateTime.UtcNow,
            };
            Recalculate(attempt, quiz, answers);
            context.QuizAttempts.Add(attempt);
            await context.SaveChangesAsync(ct);

            // Aviso al entrenador si hay preguntas abiertas por calificar.
            var macro = session.Microcycle?.Macrocycle;
            if (macro != null)
            {
                var name = (await NamesAsync(new[] { athleteId }, ct)).GetValueOrDefault(athleteId) ?? "Tu atleta";
                await notifier.NotifyAsync(macro.CoachId, athleteId, NotificationKinds.Evaluation,
                    attempt.Status == "pending_review" ? $"{name} respondió un cuestionario: falta calificar" : $"{name} respondió un cuestionario",
                    attempt.Status == "pending_review"
                        ? $"{quiz.Title}: {Math.Round(attempt.Percent)} % en las preguntas automáticas. Califica las preguntas abiertas."
                        : $"{quiz.Title}: {Math.Round(attempt.Percent)} % ({FormatScore(attempt.Score)} de {FormatScore(attempt.MaxScore)} puntos).",
                    quiz.QuizId, ct,
                    attempt.Status == "pending_review"
                        ? NotificationTargets.QuizAttempt(attempt.QuizAttemptId)
                        : NotificationTargets.QuizResults(quiz.QuizId));
            }

            return ResponseContract<QuizAttemptDto>.Ok(ToDto(attempt, quiz, null, withAnswers: true),
                attempt.Status == "pending_review" ? "Respuestas enviadas. Tu entrenador calificará las preguntas abiertas." : "¡Respuestas enviadas!");
        }

        // ══════════════════════════════════════════════════════════════
        // CALIFICACIÓN
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// ES: Opción única y V/F: todo o nada. Selección múltiple: crédito parcial
        /// (aciertos − errores) / correctas, mínimo 0. Abierta: queda pendiente del entrenador.
        /// </summary>
        private static void Grade(QuizItem item, StoredAnswer ans)
        {
            if (item.Type == RuleQuestionBank.Open)
            {
                ans.Points = null;
                ans.Correct = null;
                return;
            }
            var options = Options(item.OptionsJson);
            var correct = options.Where(o => o.Correct).Select(o => o.Id).ToHashSet();
            var selected = ans.Selected.ToHashSet();
            if (item.Type == RuleQuestionBank.Multiple)
            {
                var hits = selected.Count(correct.Contains);
                var wrong = selected.Count(s => !correct.Contains(s));
                var ratio = correct.Count == 0 ? 0 : Math.Max(0, (hits - wrong) / (double)correct.Count);
                ans.Points = Math.Round(item.Points * ratio, 2);
                ans.Correct = selected.SetEquals(correct);
            }
            else
            {
                ans.Correct = selected.Count == 1 && correct.Contains(selected.First());
                ans.Points = ans.Correct == true ? item.Points : 0;
            }
        }

        private static void Recalculate(QuizAttempt a, Quiz quiz, List<StoredAnswer> answers)
        {
            a.MaxScore = quiz.Items.Sum(i => i.Points);
            a.Score = Math.Round(answers.Sum(x => x.Points ?? 0), 2);
            a.Percent = a.MaxScore <= 0 ? 0 : Math.Round(a.Score * 100 / a.MaxScore, 1);
            var pendingOpen = quiz.Items.Any(i => i.Type == RuleQuestionBank.Open &&
                                                  answers.FirstOrDefault(x => x.ItemId == i.QuizItemId)?.Points == null);
            var hasOpen = quiz.Items.Any(i => i.Type == RuleQuestionBank.Open);
            a.Status = pendingOpen ? "pending_review" : hasOpen ? "graded" : "submitted";
            a.AnswersJson = JsonSerializer.Serialize(answers, Json);
        }

        // ══════════════════════════════════════════════════════════════
        // UTILIDADES
        // ══════════════════════════════════════════════════════════════

        private async Task<(SessionPart?, Quiz?, string?)> AthletePartAsync(Guid athleteId, Guid partId, CancellationToken ct)
        {
            var part = await context.SessionParts
                .Include(p => p.TrainingSession!).ThenInclude(s => s.Microcycle!).ThenInclude(m => m.Macrocycle)
                .FirstOrDefaultAsync(p => p.SessionPartId == partId, ct);
            if (part?.QuizId is null || part.TrainingSession?.Microcycle?.Macrocycle?.AthleteId != athleteId)
                return (null, null, "El cuestionario no existe o no es tuyo.");
            var quiz = await LoadQuizAsync(part.QuizId.Value, ct);
            if (quiz is null) return (null, null, "El cuestionario ya no existe.");
            return (part, quiz, null);
        }

        private Task<Quiz?> LoadQuizAsync(Guid id, CancellationToken ct) =>
            context.Quizzes.AsNoTracking().Include(q => q.Items).FirstOrDefaultAsync(q => q.QuizId == id, ct);

        private async Task<QuizDto> ToDtoAsync(Quiz q, CancellationToken ct) => new()
        {
            QuizId = q.QuizId,
            Title = q.Title,
            Description = q.Description,
            TeamId = q.TeamId,
            PassPercent = q.PassPercent,
            ShuffleQuestions = q.ShuffleQuestions,
            ShuffleOptions = q.ShuffleOptions,
            MaxScore = q.Items.Sum(i => i.Points),
            Attempts = await context.QuizAttempts.CountAsync(a => a.QuizId == q.QuizId && a.SubmittedAt != null, ct),
            Items = q.Items.OrderBy(i => i.Order).Select(i => new QuizItemDto
            {
                ItemId = i.QuizItemId,
                Order = i.Order,
                Points = i.Points,
                SourceId = i.SourceId,
                Type = i.Type,
                Topic = i.Topic,
                RuleRef = i.RuleRef,
                Text = i.Text,
                Options = Options(i.OptionsJson).Select(o => new QuestionOptionDto { Id = o.Id, Text = o.Text, Correct = o.Correct }).ToList(),
                Explanation = i.Explanation,
            }).ToList(),
        };

        private static QuizAttemptDto ToDto(QuizAttempt a, Quiz quiz, string? athleteName, bool withAnswers)
        {
            var dto = new QuizAttemptDto
            {
                AttemptId = a.QuizAttemptId,
                QuizId = a.QuizId,
                QuizTitle = quiz.Title,
                AthleteId = a.AthleteId,
                AthleteName = athleteName,
                SessionPartId = a.SessionPartId,
                SubmittedAt = a.SubmittedAt is { } s ? DateTime.SpecifyKind(s, DateTimeKind.Utc) : null,
                Score = a.Score,
                MaxScore = a.MaxScore,
                Percent = a.Percent,
                PassPercent = quiz.PassPercent,
                Passed = a.Status != "pending_review" && a.Percent >= quiz.PassPercent,
                Status = a.Status,
            };
            if (!withAnswers) return dto;
            var answers = Answers(a);
            dto.Answers = quiz.Items.OrderBy(i => i.Order).Select(i =>
            {
                var ans = answers.FirstOrDefault(x => x.ItemId == i.QuizItemId);
                return new AnswerResultDto
                {
                    ItemId = i.QuizItemId,
                    Order = i.Order,
                    Type = i.Type,
                    Text = i.Text,
                    RuleRef = i.RuleRef,
                    Options = Options(i.OptionsJson).Select(o => new QuestionOptionDto { Id = o.Id, Text = o.Text, Correct = o.Correct }).ToList(),
                    Selected = ans?.Selected ?? new List<string>(),
                    TextAnswer = ans?.Text,
                    Correct = ans?.Correct,
                    Points = ans?.Points,
                    MaxPoints = i.Points,
                    Explanation = i.Explanation,
                    Feedback = ans?.Feedback,
                };
            }).ToList();
            return dto;
        }

        private static List<StoredAnswer> Answers(QuizAttempt a)
        {
            try { return JsonSerializer.Deserialize<List<StoredAnswer>>(a.AnswersJson, Json) ?? new(); }
            catch { return new(); }
        }

        private static List<StoredOption> Options(string json)
        {
            try { return JsonSerializer.Deserialize<List<StoredOption>>(json, Json) ?? new(); }
            catch { return new(); }
        }

        private static QuestionDto Official(RuleQuestionBank.Question q) => new()
        {
            Id = q.Id,
            Source = "official",
            Type = q.Type,
            Topic = q.Topic,
            Difficulty = q.Difficulty,
            RuleRef = q.RuleRef,
            Text = q.Text,
            Options = q.Options.Select(o => new QuestionOptionDto { Id = o.Id, Text = o.Text, Correct = o.Correct }).ToList(),
            Explanation = q.Explanation,
        };

        /// <summary>ES: Pregunta oficial guardada en la base (back office): como las del banco, pero editable allí.</summary>
        private static QuestionDto OfficialDb(RuleQuestion q)
        {
            var dto = Mine(q);
            dto.Source = "official";
            return dto;
        }

        private static QuestionDto Mine(RuleQuestion q) => new()
        {
            Id = q.RuleQuestionId.ToString(),
            Source = "mine",
            Type = q.Type,
            Topic = q.Topic,
            Difficulty = q.Difficulty,
            RuleRef = q.RuleRef,
            Text = q.Text,
            Options = Options(q.OptionsJson).Select(o => new QuestionOptionDto { Id = o.Id, Text = o.Text, Correct = o.Correct }).ToList(),
            Explanation = q.Explanation,
        };

        /// <summary>ES: Valida el tipo, el texto y las opciones; asigna ids a las opciones que no tienen.</summary>
        private static (List<StoredOption>, string?) ValidateQuestion(string type, string text, List<QuestionOptionDto> options)
        {
            if (!Types.Contains(type)) return (new(), "Tipo de pregunta no válido.");
            if (string.IsNullOrWhiteSpace(text) || text.Trim().Length < 5) return (new(), "Escribe el enunciado de la pregunta.");
            if (type == RuleQuestionBank.Open) return (new(), null);
            if (type == RuleQuestionBank.TrueFalse)
            {
                var marked = options.FirstOrDefault(o => o.Correct == true);
                if (marked is null) return (new(), "Indica si la afirmación es verdadera o falsa.");
                var isTrue = marked.Id == "v" || (marked.Text ?? "").Trim().ToLowerInvariant().StartsWith("verd");
                return (new List<StoredOption> { new("v", "Verdadero", isTrue), new("f", "Falso", !isTrue) }, null);
            }
            var clean = options.Where(o => !string.IsNullOrWhiteSpace(o.Text)).ToList();
            if (clean.Count < 2) return (new(), "La pregunta necesita al menos 2 opciones.");
            if (clean.Count > 6) return (new(), "Máximo 6 opciones por pregunta.");
            var correct = clean.Count(o => o.Correct == true);
            if (correct == 0) return (new(), "Marca al menos una opción correcta.");
            if (type == RuleQuestionBank.Single && correct > 1) return (new(), "En opción única solo puede haber una respuesta correcta.");
            var letters = new[] { "a", "b", "c", "d", "e", "f" };
            return (clean.Select((o, i) => new StoredOption(letters[i], o.Text.Trim(), o.Correct == true)).ToList(), null);
        }

        private static string? ValidateQuiz(SaveQuizDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Title)) return "Ponle un título al cuestionario.";
            if (dto.Items.Count == 0) return "Agrega al menos una pregunta.";
            if (dto.Items.Count > 100) return "Máximo 100 preguntas por cuestionario.";
            if (dto.PassPercent is < 0 or > 100) return "El porcentaje para aprobar va de 0 a 100.";
            for (var i = 0; i < dto.Items.Count; i++)
            {
                var it = dto.Items[i];
                if (it.Points is <= 0 or > 100) return $"Pregunta {i + 1}: los puntos deben estar entre 0 y 100.";
                var (_, err) = ValidateQuestion(it.Type, it.Text, it.Options);
                if (err != null) return $"Pregunta {i + 1}: {err}";
            }
            return null;
        }

        private static void Apply(Quiz quiz, SaveQuizDto dto)
        {
            quiz.Title = Clean(dto.Title, 150)!;
            quiz.Description = Clean(dto.Description, 1000);
            quiz.TeamId = dto.TeamId;
            quiz.PassPercent = dto.PassPercent;
            quiz.ShuffleQuestions = dto.ShuffleQuestions;
            quiz.ShuffleOptions = dto.ShuffleOptions;
        }

        private static IEnumerable<QuizItem> BuildItems(Guid quizId, List<QuizItemDto> items) =>
            items.Select((i, idx) => BuildItem(quizId, i, idx + 1));

        private static QuizItem BuildItem(Guid quizId, QuizItemDto i, int order)
        {
            var item = new QuizItem { QuizItemId = Guid.NewGuid(), QuizId = quizId };
            Fill(item, i, order);
            return item;
        }

        private static void Fill(QuizItem item, QuizItemDto i, int order)
        {
            var (options, _) = ValidateQuestion(i.Type, i.Text, i.Options);
            item.Order = order;
            item.Points = Math.Round(i.Points, 2);
            item.SourceId = Clean(i.SourceId, 60);
            item.Type = i.Type;
            item.Topic = Clean(i.Topic, 80);
            item.RuleRef = Clean(i.RuleRef, 40);
            item.Text = i.Text.Trim();
            item.OptionsJson = JsonSerializer.Serialize(options, Json);
            item.Explanation = Clean(i.Explanation, 4000);
        }

        private async Task<Dictionary<Guid, string>> NamesAsync(IEnumerable<Guid> ids, CancellationToken ct)
        {
            var list = ids.Distinct().ToList();
            return await context.Users.AsNoTracking()
                .Where(u => list.Contains(u.UserId))
                .ToDictionaryAsync(u => u.UserId, u => $"{u.FirstName} {u.LastName}".Trim(), ct);
        }

        private async Task<bool> CanManageAsync(Guid userId, Macrocycle? macro, CancellationToken ct) =>
            macro is not null && !(await context.FormerAthletesAsync(macro.TeamId, ct)).Contains(macro.AthleteId) &&
            (macro.CoachId == userId ||
                await context.Teams.AnyAsync(t => t.TeamId == macro.TeamId &&
                    (t.CoachId == userId ||
                     context.TeamsUsers.Any(c => c.TeamId == macro.TeamId && c.UserId == userId && c.Status &&
                                                 c.User!.UserRoles!.Any(ur => ur.RolId == RoleIds.Coach))), ct));

        private static string? Clean(string? s, int max)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            s = s.Trim();
            return s.Length <= max ? s : s[..max];
        }

        private static string Norm(string? s) => (s ?? "").Trim().ToLowerInvariant();

        private static string Fold(string s) => s.Trim().ToLowerInvariant()
            .Replace('á', 'a').Replace('é', 'e').Replace('í', 'i').Replace('ó', 'o').Replace('ú', 'u');

        private static string FormatScore(double v) => v == Math.Floor(v) ? $"{v:0}" : $"{v:0.#}";
    }
}
