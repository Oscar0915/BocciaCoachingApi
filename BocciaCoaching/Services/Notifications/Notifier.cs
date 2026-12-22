using BocciaCoaching.Data;
using BocciaCoaching.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Notifications
{
    /// <summary>
    /// ES: Crea las notificaciones automáticas de la app (sesiones programadas o canceladas,
    /// sesión terminada por el atleta, macrociclos asignados, respuestas a invitaciones).
    /// Usa su propio <see cref="ApplicationDbContext"/> para no interferir con el guardado del
    /// servicio que la llama, y nunca lanza excepciones: si falla, solo lo registra.
    /// Aquí se enganchará el envío push cuando se configure Firebase.
    /// </summary>
    public interface INotifier
    {
        /// <param name="target">ES: Pantalla de la app a la que lleva ("pantalla" o "pantalla:id").</param>
        Task NotifyAsync(Guid receiverId, Guid senderId, string kind, string title, string message,
            Guid? referenceId = null, CancellationToken ct = default, string? target = null);

        /// <summary>ES: El entrenador programó sesiones de un microciclo → al atleta.</summary>
        Task SessionsPlannedAsync(Guid microcycleId, Guid coachId, int count, CancellationToken ct = default);

        /// <summary>ES: Una sesión pasó a cancelada → al atleta.</summary>
        Task SessionCancelledAsync(Guid sessionId, CancellationToken ct = default);

        /// <summary>ES: El atleta terminó su sesión (con su retroalimentación) → a su entrenador.</summary>
        Task SessionFinishedAsync(Guid sessionId, CancellationToken ct = default);

        /// <summary>ES: El atleta empezó a entrenar → a su entrenador (y al dueño del equipo), con enlace al seguimiento en vivo.</summary>
        Task SessionStartedAsync(Guid sessionId, CancellationToken ct = default);

        /// <summary>ES: Se creó o actualizó el macrociclo de un atleta desde el general del equipo.</summary>
        Task MacrocycleAssignedAsync(Guid macrocycleId, Guid coachId, bool updated, CancellationToken ct = default);
    }

    /// <summary>ES: Pantallas de la app a las que llevan las notificaciones.</summary>
    public static class NotificationTargets
    {
        public const string AthleteTraining = "athlete-training";
        public const string AthleteCalendar = "athlete-calendar";
        public const string MyEvaluations = "my-evaluations";
        public static string TrainingSession(Guid id) => $"training-session:{id}";
        public static string Achievements(Guid athleteId) => $"achievements:{athleteId}";
        public static string QuizPart(Guid partId) => $"quiz-part:{partId}";
        public static string QuizAttempt(Guid attemptId) => $"quiz-attempt:{attemptId}";
        public static string QuizResults(Guid quizId) => $"quiz-results:{quizId}";
        public static string Team(Guid teamId) => $"team:{teamId}";
        /// <summary>ES: Días de entrenamiento de un atleta (entrenador).</summary>
        public static string AthleteAvailability(Guid athleteId) => $"athlete-availability:{athleteId}";
        /// <summary>ES: Seguimiento en vivo de una sesión (entrenador).</summary>
        public static string LiveTraining(Guid sessionId) => $"live-training:{sessionId}";
    }

    public sealed class Notifier(IServiceScopeFactory scopes, ILogger<Notifier> logger) : INotifier
    {
        /// <summary>ES: Ventana en la que un aviso igual (mismo destinatario, tipo y referencia) se actualiza en vez de repetirse.</summary>
        private static readonly TimeSpan DedupeWindow = TimeSpan.FromMinutes(10);

        public async Task NotifyAsync(Guid receiverId, Guid senderId, string kind, string title, string message,
            Guid? referenceId = null, CancellationToken ct = default, string? target = null)
        {
            if (receiverId == Guid.Empty || senderId == Guid.Empty) return;
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                await AddAsync(db, receiverId, senderId, kind, title, message, referenceId, ct, target);
                await db.SaveChangesAsync(ct);
            }
            catch (Exception e)
            {
                logger.LogWarning(e, "No se pudo crear la notificación {Kind} para {Receiver}", kind, receiverId);
            }
        }

        private static async Task AddAsync(ApplicationDbContext db, Guid receiverId, Guid senderId, string kind,
            string title, string message, Guid? referenceId, CancellationToken ct, string? target = null)
        {
            var now = DateTime.UtcNow;
            var since = now - DedupeWindow;
            // Si el mismo aviso ya está sin leer y es reciente, se actualiza (p. ej. guardar el plan dos veces).
            var recent = referenceId == null
                ? null
                : await db.NotificationMessage.FirstOrDefaultAsync(m =>
                    m.ReceiverId == receiverId && m.Kind == kind && m.ReferenceId == referenceId &&
                    m.ReadAt == null && m.HiddenAt == null && m.CreatedAt >= since, ct);
            if (recent != null)
            {
                recent.Title = Trim(title, 150);
                recent.Message = message;
                recent.Target = target;
                recent.CreatedAt = now;
                return;
            }
            db.NotificationMessage.Add(new NotificationMessage
            {
                NotificationMessageId = Guid.NewGuid(),
                ReceiverId = receiverId,
                SenderId = senderId,
                NotificationTypeId = NotificationKinds.TypeId(kind),
                Kind = kind,
                Title = Trim(title, 150),
                Message = message,
                ReferenceId = referenceId,
                Target = target,
                Status = true,
                CreatedAt = now,
            });
        }

        public async Task SessionsPlannedAsync(Guid microcycleId, Guid coachId, int count, CancellationToken ct = default)
        {
            if (count <= 0) return;
            await RunAsync(async db =>
            {
                var micro = await db.Microcycles.AsNoTracking()
                    .Where(m => m.MicrocycleId == microcycleId)
                    .Select(m => new { m.MicrocycleId, m.Number, m.StartDate, AthleteId = m.Macrocycle!.AthleteId })
                    .FirstOrDefaultAsync(ct);
                if (micro is null) return;
                var coach = await NameAsync(db, coachId, ct) ?? "Tu entrenador";
                await AddAsync(db, micro.AthleteId, coachId, NotificationKinds.Training,
                    "Nuevas sesiones de entrenamiento",
                    $"{coach} programó {(count == 1 ? "1 sesión" : $"{count} sesiones")} para la semana del {micro.StartDate:dd/MM} " +
                    $"(semana {micro.Number}). Revisa tu calendario.",
                    micro.MicrocycleId, ct, NotificationTargets.AthleteTraining);
            }, ct);
        }

        public async Task SessionCancelledAsync(Guid sessionId, CancellationToken ct = default)
        {
            await RunAsync(async db =>
            {
                var s = await db.TrainingSessions.AsNoTracking()
                    .Where(x => x.TrainingSessionId == sessionId)
                    .Select(x => new
                    {
                        x.DayOfWeek,
                        x.Microcycle!.StartDate,
                        AthleteId = x.Microcycle.Macrocycle!.AthleteId,
                        CoachId = x.Microcycle.Macrocycle.CoachId,
                    })
                    .FirstOrDefaultAsync(ct);
                if (s is null) return;
                var date = s.StartDate.Date.AddDays(DayOffset(s.DayOfWeek));
                await AddAsync(db, s.AthleteId, s.CoachId, NotificationKinds.Training,
                    "Sesión cancelada",
                    $"Tu entrenador canceló la sesión del {DayLabel(s.DayOfWeek)} {date:dd/MM}.",
                    sessionId, ct, NotificationTargets.AthleteTraining);
            }, ct);
        }

        public async Task SessionFinishedAsync(Guid sessionId, CancellationToken ct = default)
        {
            await RunAsync(async db =>
            {
                var s = await db.TrainingSessions.AsNoTracking()
                    .Include(x => x.Parts).ThenInclude(p => p.Sections)
                    .Include(x => x.Microcycle!).ThenInclude(m => m.Macrocycle)
                    .FirstOrDefaultAsync(x => x.TrainingSessionId == sessionId, ct);
                var macro = s?.Microcycle?.Macrocycle;
                if (s is null || macro is null) return;

                var athlete = await NameAsync(db, macro.AthleteId, ct) ?? "Tu atleta";
                var sections = s.Parts.SelectMany(p => p.Sections).ToList();
                var done = sections.Count(x => (x.Status ?? "").Trim().ToLowerInvariant() == "terminada");
                var withHits = sections.Where(x => x.Hits != null).ToList();
                var throws = withHits.Sum(x => x.NumberOfThrows);
                var parts = new List<string> { $"{done}/{sections.Count} tandas" };
                if (throws > 0) parts.Add($"{Math.Round(withHits.Sum(x => x.Hits!.Value) * 100.0 / throws)} % de aciertos");
                if (s.StartFatigueRpe != null) parts.Add($"llegó con fatiga {s.StartFatigueRpe}/10");
                if (s.AthleteRpe != null)
                    parts.Add(s.PlannedRpe != null
                        ? $"esfuerzo {s.AthleteRpe}/10 (esperabas {s.PlannedRpe}/10)"
                        : $"esfuerzo {s.AthleteRpe}/10");
                if (s.AthleteSatisfaction is >= 1 and <= 5)
                    parts.Add(new[] { "se sintió mal", "regular", "normal", "bien", "excelente" }[s.AthleteSatisfaction.Value - 1]);
                var text = string.Join(" · ", parts) + ".";
                if (!string.IsNullOrWhiteSpace(s.AthleteFeedback))
                    text += $" «{Trim(s.AthleteFeedback.Trim(), 160)}»";

                await AddAsync(db, macro.CoachId, macro.AthleteId, NotificationKinds.Feedback,
                    $"{athlete} terminó su sesión", text, sessionId, ct, NotificationTargets.TrainingSession(sessionId));
            }, ct);
        }

        public async Task SessionStartedAsync(Guid sessionId, CancellationToken ct = default)
        {
            await RunAsync(async db =>
            {
                var s = await db.TrainingSessions.AsNoTracking()
                    .Include(x => x.Parts).ThenInclude(p => p.Sections)
                    .Include(x => x.Microcycle!).ThenInclude(m => m.Macrocycle)
                    .FirstOrDefaultAsync(x => x.TrainingSessionId == sessionId, ct);
                var macro = s?.Microcycle?.Macrocycle;
                if (s is null || macro is null) return;

                var athlete = await NameAsync(db, macro.AthleteId, ct) ?? "Tu atleta";
                var sections = s.Parts.SelectMany(p => p.Sections).ToList();
                var parts = new List<string>
                {
                    $"{s.Parts.Count} {(s.Parts.Count == 1 ? "bloque" : "bloques")}",
                    $"{sections.Sum(x => x.NumberOfThrows)} lanzamientos",
                };
                if (s.StartFatigueRpe != null) parts.Add($"llegó con fatiga {s.StartFatigueRpe}/10");
                var text = string.Join(" · ", parts) + ". Toca para seguirlo en vivo y calificar cada bloque.";

                var receivers = new HashSet<Guid> { macro.CoachId };
                var owner = await db.Teams.AsNoTracking()
                    .Where(t => t.TeamId == macro.TeamId).Select(t => (Guid?)t.CoachId).FirstOrDefaultAsync(ct);
                if (owner is { } o && o != Guid.Empty) receivers.Add(o);
                receivers.Remove(macro.AthleteId);
                foreach (var r in receivers)
                    await AddAsync(db, r, macro.AthleteId, NotificationKinds.Training,
                        $"{athlete} empezó a entrenar", text, sessionId, ct, NotificationTargets.LiveTraining(sessionId));
            }, ct);
        }

        public async Task MacrocycleAssignedAsync(Guid macrocycleId, Guid coachId, bool updated, CancellationToken ct = default)
        {
            await RunAsync(async db =>
            {
                var m = await db.Macrocycles.AsNoTracking()
                    .Where(x => x.MacrocycleId == macrocycleId)
                    .Select(x => new { x.AthleteId, x.Name, x.StartDate, x.EndDate })
                    .FirstOrDefaultAsync(ct);
                if (m is null) return;
                await AddAsync(db, m.AthleteId, coachId, NotificationKinds.Planning,
                    updated ? "Tu macrociclo se actualizó" : "Tienes un nuevo macrociclo",
                    $"{m.Name}: del {m.StartDate:dd/MM/yyyy} al {m.EndDate:dd/MM/yyyy}. Revisa tus competencias y tu plan de la temporada.",
                    macrocycleId, ct, NotificationTargets.AthleteCalendar);
            }, ct);
        }

        // ── Utilidades ─────────────────────────────────────────────────

        private async Task RunAsync(Func<ApplicationDbContext, Task> work, CancellationToken ct)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                await work(db);
                await db.SaveChangesAsync(ct);
            }
            catch (Exception e)
            {
                logger.LogWarning(e, "No se pudo crear una notificación automática");
            }
        }

        internal static async Task<string?> NameAsync(ApplicationDbContext db, Guid userId, CancellationToken ct)
        {
            var u = await db.Users.AsNoTracking()
                .Where(x => x.UserId == userId)
                .Select(x => new { x.FirstName, x.LastName })
                .FirstOrDefaultAsync(ct);
            var name = u is null ? null : $"{u.FirstName} {u.LastName}".Trim();
            return string.IsNullOrWhiteSpace(name) ? null : name;
        }

        private static string Trim(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";

        private static int DayOffset(string? day) => (day ?? "").Trim().ToLowerInvariant() switch
        {
            "martes" => 1,
            "miercoles" or "miércoles" => 2,
            "jueves" => 3,
            "viernes" => 4,
            "sabado" or "sábado" => 5,
            "domingo" => 6,
            _ => 0,
        };

        private static string DayLabel(string? day) => (day ?? "").Trim().ToLowerInvariant() switch
        {
            "miercoles" => "miércoles",
            "sabado" => "sábado",
            var d => d,
        };
    }
}
