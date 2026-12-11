using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Session;
using BocciaCoaching.Models.Entities;
using Microsoft.AspNetCore.Http;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Training
{
    public interface IAthleteTrainingService
    {
        Task<ResponseContract<TrainingStreakDto>> GetStreakAsync(Guid athleteId, TimeZoneInfo zone, CancellationToken ct = default);
        Task<ResponseContract<TrainingPlayerDto>> GetSessionAsync(Guid athleteId, Guid sessionId, TimeZoneInfo zone, CancellationToken ct = default);
        Task<ResponseContract<TrainingPlayerDto>> StartAsync(Guid athleteId, Guid sessionId, StartTrainingDto dto, TimeZoneInfo zone, CancellationToken ct = default);
        Task<ResponseContract<TrainingPlayerSectionDto>> SetSectionAsync(Guid athleteId, Guid sectionId, TrainingSectionResultDto dto, CancellationToken ct = default);
        Task<ResponseContract<TrainingFinishResultDto>> FinishAsync(Guid athleteId, Guid sessionId, FinishTrainingDto dto, TimeZoneInfo zone, CancellationToken ct = default);
        Task<ResponseContract<TrainingPlayerDto>> UploadPhotoAsync(Guid athleteId, Guid sessionId, IFormFile file, TimeZoneInfo zone, CancellationToken ct = default);
        Task<ResponseContract<TrainingPlayerDto>> DeletePhotoAsync(Guid athleteId, Guid sessionId, int slot, TimeZoneInfo zone, CancellationToken ct = default);
        Task<ResponseContract<TrainingPlayerDto>> SetPartRpeAsync(Guid athleteId, Guid partId, PartRpeDto dto, TimeZoneInfo zone, CancellationToken ct = default);
        Task<ResponseContract<TrainingPlayerDto>> UploadPartPhotoAsync(Guid athleteId, Guid partId, IFormFile file, TimeZoneInfo zone, CancellationToken ct = default);
        Task<ResponseContract<TrainingPlayerDto>> DeletePartPhotoAsync(Guid athleteId, Guid partId, TimeZoneInfo zone, CancellationToken ct = default);
        Task<ResponseContract<TrainingPlayerDto>> SetOrderAsync(Guid athleteId, Guid sessionId, PartOrderDto dto, TimeZoneInfo zone, CancellationToken ct = default);
        Task<ResponseContract<TrainingPlayerDto>> PauseAsync(Guid athleteId, Guid sessionId, bool pause, TimeZoneInfo zone, CancellationToken ct = default);

        /// <summary>
        /// ES: Entrenador que conduce la sesión desde su dispositivo (el atleta no tiene uno). Sin ubicación
        /// obligatoria ni ritmo mínimo; los aciertos quedan también como del entrenador. Null = el propio atleta.
        /// </summary>
        Guid? CoachActorId { get; set; }
    }

    /// <summary>
    /// ES: Modo entrenamiento del atleta: inicia o retoma su sesión, marca cada ejercicio como hecho
    /// o no hecho, la termina y calcula su racha (sesiones programadas cumplidas seguidas) y su XP.
    /// El atleta siempre es el del token: solo puede tocar sus propias sesiones.
    /// </summary>
    public sealed class AthleteTrainingService(
        ApplicationDbContext context,
        TimeProvider timeProvider,
        IFileStorageService fileStorage,
        Notifications.INotifier notifier,
        Planning.ITechnicalCatalogService catalog,
        ILogger<AthleteTrainingService> logger) : IAthleteTrainingService
    {
        public const string Pending = "pendiente";
        public const string Done = "terminada";
        public const string Skipped = "no_realizada";
        private const int XpPerSection = 10;
        private const int XpPerSession = 50;
        private const int XpPerLevel = 500;

        public Guid? CoachActorId { get; set; }
        private bool ByCoach => CoachActorId != null;

        private static bool IsDone(string? status) => Norm(status) is "terminada" or "finalizada";
        private static bool IsCancelled(string? status) => Norm(status) == "cancelada";
        private static bool IsInProgress(string? status) => Norm(status) == "en_proceso";

        /// <summary>ES: Ejercicio de "solo aciertos": lanza hasta lograr la meta, con tope.</summary>
        private static bool OpenGoal(SessionSection s) => Norm(s.GoalMode) == "aciertos" && s.TargetHits is > 0;

        /// <summary>
        /// ES: El atleta solo registra mientras la sesión está en curso; terminada queda cerrada
        /// (solo la ve). El entrenador, en modo entrenador, todavía puede completar o corregir.
        /// </summary>
        private bool CanRecord(string? status) => IsInProgress(status) || (ByCoach && IsDone(status));

        private const string ClosedMessage = "La sesión ya terminó: solo puedes verla.";
        private static string Norm(string? status) => (status ?? "").Trim().ToLowerInvariant();

        private sealed class SessionRow
        {
            public Guid Id { get; set; }
            public string DayOfWeek { get; set; } = string.Empty;
            public string Status { get; set; } = string.Empty;
            public int Duration { get; set; }
            public DateTime? StartTime { get; set; }
            public DateTime? EndTime { get; set; }
            public DateTime MicroStart { get; set; }
            public int MicroNumber { get; set; }
            public string MicroType { get; set; } = string.Empty;
            public string MacroName { get; set; } = string.Empty;
            public int Throws { get; set; }
            public int Sections { get; set; }
            public int SectionsDone { get; set; }
            public string? ScheduledTime { get; set; }
            public DateTime CreatedAt { get; set; }
            public int DayIndex { get; set; } = 1;
            public int DayCount { get; set; } = 1;
            public DateTime Date => MicroStart.Date.AddDays(DayOffset(DayOfWeek));
        }

        // ══════════════════════════════════════════════════════════════
        // RACHA
        // ══════════════════════════════════════════════════════════════

        public async Task<ResponseContract<TrainingStreakDto>> GetStreakAsync(Guid athleteId, TimeZoneInfo zone, CancellationToken ct = default)
        {
            try
            {
                return ResponseContract<TrainingStreakDto>.Ok(await BuildStreakAsync(athleteId, zone, ct), "Racha de entrenamiento");
            }
            catch (Exception e)
            {
                logger.LogError(e, "Error al calcular la racha del atleta {Athlete}", athleteId);
                return ResponseContract<TrainingStreakDto>.Fail("No se pudo cargar tu progreso de entrenamiento.");
            }
        }

        private async Task<TrainingStreakDto> BuildStreakAsync(Guid athleteId, TimeZoneInfo zone, CancellationToken ct)
        {
            var today = TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), zone).Date;
            var since = today.AddYears(-2);

            var rows = await context.TrainingSessions.AsNoTracking()
                .Where(s => s.Microcycle != null && s.Microcycle.Macrocycle != null &&
                            s.Microcycle.Macrocycle.AthleteId == athleteId && s.Microcycle.StartDate >= since)
                .Select(s => new SessionRow
                {
                    Id = s.TrainingSessionId,
                    DayOfWeek = s.DayOfWeek,
                    Status = s.Status,
                    Duration = s.Duration,
                    StartTime = s.StartTime,
                    EndTime = s.EndTime,
                    MicroStart = s.Microcycle!.StartDate,
                    MicroNumber = s.Microcycle.Number,
                    MicroType = s.Microcycle.Type,
                    MacroName = s.Microcycle.Macrocycle!.Name,
                    Throws = s.Parts.SelectMany(p => p.Sections).Sum(x => x.NumberOfThrows),
                    Sections = s.Parts.SelectMany(p => p.Sections).Count(),
                    SectionsDone = s.Parts.SelectMany(p => p.Sections).Count(x => x.Status == Done),
                    ScheduledTime = s.ScheduledTime,
                    CreatedAt = s.CreatedAt,
                })
                .ToListAsync(ct);

            // Puede haber varias sesiones el mismo día: se ordenan por la hora programada y la creación.
            var sessions = rows.Where(r => !IsCancelled(r.Status))
                .OrderBy(r => r.Date).ThenBy(r => SessionTime.SortKey(r.ScheduledTime)).ThenBy(r => r.CreatedAt)
                .ToList();
            foreach (var g in sessions.GroupBy(r => r.Date))
            {
                var i = 0;
                var n = g.Count();
                foreach (var r in g)
                {
                    r.DayIndex = ++i;
                    r.DayCount = n;
                }
            }
            var past = sessions.Where(r => r.Date <= today).ToList();

            // Racha actual: desde la más reciente hacia atrás; la de hoy aún pendiente no la rompe.
            var current = 0;
            foreach (var r in past.AsEnumerable().Reverse())
            {
                if (IsDone(r.Status)) current++;
                else if (r.Date < today) break;
            }

            // Mejor racha histórica.
            int best = 0, run = 0;
            foreach (var r in past)
            {
                if (IsDone(r.Status)) best = Math.Max(best, ++run);
                else if (r.Date < today) run = 0;
            }
            best = Math.Max(best, current);

            var done = sessions.Where(r => IsDone(r.Status)).ToList();
            var xp = sessions.Sum(r => r.SectionsDone) * XpPerSection + done.Count * XpPerSession;
            var totalMinutes = done.Sum(r => r.StartTime.HasValue && r.EndTime.HasValue && r.EndTime > r.StartTime
                ? (int)Math.Round((r.EndTime.Value - r.StartTime.Value).TotalMinutes)
                : r.Duration);

            // Semana actual (lunes a domingo).
            var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
            var week = Enumerable.Range(0, 7).Select(i =>
            {
                var date = monday.AddDays(i);
                var day = sessions.Where(r => r.Date == date).ToList();
                var state = day.Count == 0 ? "rest"
                    : day.Any(r => IsDone(r.Status)) && day.All(r => IsDone(r.Status)) ? "done"
                    : day.Any(r => IsInProgress(r.Status)) ? "in_progress"
                    : date < today ? (day.Any(r => IsDone(r.Status)) ? "done" : "missed")
                    : "pending";
                return new StreakDayDto { Date = date, State = state, IsToday = date == today };
            }).ToList();
            var weekSessions = sessions.Where(r => r.Date >= monday && r.Date < monday.AddDays(7)).ToList();

            var inProgress = sessions.Where(r => IsInProgress(r.Status)).OrderByDescending(r => r.StartTime).FirstOrDefault();
            var todayPending = sessions.FirstOrDefault(r => r.Date == today && !IsDone(r.Status) && !IsInProgress(r.Status));
            var currentSession = inProgress ?? todayPending;

            var dto = new TrainingStreakDto
            {
                CurrentStreak = current,
                BestStreak = best,
                TotalCompleted = done.Count,
                TotalMinutes = totalMinutes,
                TotalThrows = done.Sum(r => r.Throws),
                Xp = xp,
                Level = xp / XpPerLevel + 1,
                LevelXp = xp % XpPerLevel,
                LevelGoal = XpPerLevel,
                WeekScheduled = weekSessions.Count,
                WeekCompleted = weekSessions.Count(r => IsDone(r.Status)),
                Week = week,
                Current = currentSession is null ? null : Card(currentSession),
                Upcoming = sessions
                    .Where(r => r.Date >= today && !IsDone(r.Status) && r.Id != currentSession?.Id)
                    .Take(5).Select(Card).ToList(),
                Recent = done.OrderByDescending(r => r.EndTime ?? r.Date).Take(5).Select(Card).ToList(),
                Today = sessions.Where(r => r.Date == today).Select(Card).ToList(),
                StreakAtRisk = current > 0 && todayPending is not null,
            };
            dto.Message = Motivation(dto, todayPending is not null || inProgress is not null);
            return dto;
        }

        private static TrainingSessionCardDto Card(SessionRow r) => new()
        {
            TrainingSessionId = r.Id,
            Date = r.Date,
            DayOfWeek = r.DayOfWeek,
            Status = r.Status,
            MacrocycleName = r.MacroName,
            MicrocycleNumber = r.MicroNumber,
            MicrocycleType = r.MicroType,
            Duration = r.Duration,
            Throws = r.Throws,
            Sections = r.Sections,
            SectionsDone = r.SectionsDone,
            DurationSeconds = r.StartTime.HasValue && r.EndTime.HasValue && r.EndTime > r.StartTime
                ? (int)(r.EndTime.Value - r.StartTime.Value).TotalSeconds
                : null,
            ScheduledTime = SessionTime.Normalize(r.ScheduledTime),
            DayIndex = r.DayIndex,
            DayCount = r.DayCount,
        };

        private static string Motivation(TrainingStreakDto s, bool hasToday)
        {
            if (s.Current is not null && IsInProgress(s.Current.Status))
                return "Tienes una sesión en curso. ¡Termínala para sumar a tu racha!";
            if (s.StreakAtRisk)
                return $"¡No pierdas tu racha de {s.CurrentStreak}! Completa la sesión de hoy.";
            if (hasToday)
                return "Tu sesión de hoy te espera. ¡Empieza tu racha!";
            if (s.CurrentStreak >= 10)
                return $"¡Imparable! {s.CurrentStreak} sesiones seguidas.";
            if (s.CurrentStreak >= 3)
                return $"¡Vas en racha! {s.CurrentStreak} sesiones seguidas.";
            if (s.CurrentStreak > 0)
                return "Buen comienzo. Cada sesión cuenta.";
            return s.TotalCompleted > 0
                ? "Retoma tu ritmo: la próxima sesión inicia una nueva racha."
                : "Completa tu primera sesión para empezar tu racha.";
        }

        // ══════════════════════════════════════════════════════════════
        // SESIÓN
        // ══════════════════════════════════════════════════════════════

        public async Task<ResponseContract<TrainingPlayerDto>> GetSessionAsync(Guid athleteId, Guid sessionId, TimeZoneInfo zone, CancellationToken ct = default)
        {
            try
            {
                var player = await PlayerAsync(athleteId, sessionId, zone, ct);
                return player is null
                    ? ResponseContract<TrainingPlayerDto>.NotFound("La sesión no existe o no es tuya.")
                    : ResponseContract<TrainingPlayerDto>.Ok(player);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "Error al abrir la sesión {Session} del atleta {Athlete}", sessionId, athleteId);
                return ResponseContract<TrainingPlayerDto>.Error("No se pudo abrir la sesión. Intenta de nuevo en un momento.");
            }
        }

        public async Task<ResponseContract<TrainingPlayerDto>> StartAsync(
            Guid athleteId, Guid sessionId, StartTrainingDto dto, TimeZoneInfo zone, CancellationToken ct = default)
        {
            var session = await context.TrainingSessions
                .Include(s => s.Microcycle!).ThenInclude(m => m.Macrocycle)
                .FirstOrDefaultAsync(s => s.TrainingSessionId == sessionId &&
                                          s.Microcycle!.Macrocycle!.AthleteId == athleteId, ct);
            if (session is null)
                return ResponseContract<TrainingPlayerDto>.NotFound("La sesión no existe o no es tuya.");
            if (IsCancelled(session.Status))
                return ResponseContract<TrainingPlayerDto>.Invalid("Esta sesión fue cancelada por tu entrenador.");

            if (Norm(session.Status) is "programada" or "")
            {
                // Varias sesiones el mismo día: solo una en curso a la vez.
                var other = await context.TrainingSessions.AsNoTracking()
                    .Where(s => s.TrainingSessionId != sessionId && s.Status == "en_proceso" &&
                                s.Microcycle!.Macrocycle!.AthleteId == athleteId)
                    .Select(s => new { s.DayOfWeek, s.ScheduledTime })
                    .FirstOrDefaultAsync(ct);
                if (other != null)
                    return ResponseContract<TrainingPlayerDto>.Invalid(
                        $"Hay otra sesión en curso ({other.DayOfWeek}{(other.ScheduledTime is null ? "" : $" {other.ScheduledTime}")}). " +
                        "Termínala antes de iniciar esta.");

                // Solo se pueden realizar las sesiones del día en curso.
                var date = session.Microcycle!.StartDate.Date.AddDays(DayOffset(session.DayOfWeek));
                var today = Today(zone);
                if (date != today)
                    return ResponseContract<TrainingPlayerDto>.Invalid(date > today
                        ? $"Esta sesión es para el {date:dd/MM}. Solo puedes realizar la sesión de hoy."
                        : "Esta sesión ya pasó. Solo puedes realizar la sesión de hoy.");

                // Ubicación: el equipo puede exigir que el atleta esté en el escenario.
                var rules = await TeamSettingsAsync(session.Microcycle.Macrocycle!.TeamId, ct);
                // Si la conduce el entrenador, él está con el atleta: no se exige la ubicación.
                if (!ByCoach && rules is { RequireLocation: true, VenueLatitude: { } vLat, VenueLongitude: { } vLng })
                {
                    if (dto.Latitude is not { } lat || dto.Longitude is not { } lng)
                        return ResponseContract<TrainingPlayerDto>.Invalid(
                            "Tu entrenador exige que estés en el escenario: activa la ubicación para iniciar la sesión.");
                    var distance = DistanceMeters(lat, lng, vLat, vLng);
                    // Se tolera la imprecisión del GPS (hasta 100 m extra).
                    var tolerance = rules.VenueRadiusMeters + Math.Min(100, Math.Max(0, dto.Accuracy ?? 0));
                    if (distance > tolerance)
                        return ResponseContract<TrainingPlayerDto>.Invalid(
                            $"Estás a {FormatDistance(distance)} de {(string.IsNullOrWhiteSpace(rules.VenueName) ? "el escenario" : rules.VenueName)}. " +
                            "Debes estar en el escenario para iniciar la sesión.");
                    session.StartDistanceMeters = Math.Round(distance, 1);
                }
                if (dto.Latitude is { } la && dto.Longitude is { } lo)
                {
                    session.StartLatitude = la;
                    session.StartLongitude = lo;
                }

                // RPE de fatiga al iniciar (0 = nada de fatiga, 10 = agotado).
                if (dto.FatigueRpe is { } fatigue)
                {
                    if (fatigue is < 0 or > 10)
                        return ResponseContract<TrainingPlayerDto>.Invalid("La fatiga debe estar entre 0 y 10.");
                    session.StartFatigueRpe = fatigue;
                }
                if (dto.Wellbeing is < 1 or > 5 || dto.AssistantWellbeing is < 1 or > 5)
                    return ResponseContract<TrainingPlayerDto>.Invalid("El bienestar va de 1 a 5.");
                if (dto.AssistantFatigue is < 0 or > 10)
                    return ResponseContract<TrainingPlayerDto>.Invalid("La fatiga del auxiliar debe estar entre 0 y 10.");
                session.StartWellbeing = dto.Wellbeing ?? session.StartWellbeing;
                session.AssistantStartFatigue = dto.AssistantFatigue ?? session.AssistantStartFatigue;
                session.AssistantStartWellbeing = dto.AssistantWellbeing ?? session.AssistantStartWellbeing;
                if (dto.PartOrder is { Count: > 0 })
                    await ApplyOrderAsync(session.TrainingSessionId, dto.PartOrder, ct);

                session.Status = "en_proceso";
                session.StartTime = DateTime.Now;
                session.UpdatedAt = DateTime.Now;
                session.StartedByCoachId = CoachActorId;
                await context.SaveChangesAsync(ct);
                if (ByCoach)
                {
                    // El atleta puede seguirla o retomarla desde su app donde la deje el entrenador.
                    await notifier.NotifyAsync(athleteId, CoachActorId!.Value, Notifications.NotificationKinds.Training,
                        "Tu entrenador inició tu sesión",
                        "La están registrando desde su dispositivo. Si tienes el tuyo, puedes continuarla donde él la deje.",
                        session.TrainingSessionId, ct, Notifications.NotificationTargets.AthleteTraining);
                }
                else
                {
                    // Aviso al entrenador para que siga el entrenamiento en vivo.
                    await notifier.SessionStartedAsync(session.TrainingSessionId, ct);
                }
            }
            else if (IsInProgress(session.Status) && session.StartTime is null)
            {
                session.StartTime = DateTime.Now;
                await context.SaveChangesAsync(ct);
            }

            var player = await PlayerAsync(athleteId, sessionId, zone, ct);
            return ResponseContract<TrainingPlayerDto>.Ok(player!, IsInProgress(session.Status) ? "¡A entrenar!" : "Sesión");
        }

        public async Task<ResponseContract<TrainingPlayerSectionDto>> SetSectionAsync(
            Guid athleteId, Guid sectionId, TrainingSectionResultDto dto, CancellationToken ct = default)
        {
            var section = await context.SessionSections
                .Include(x => x.SessionPart!).ThenInclude(p => p.TrainingSession!).ThenInclude(s => s.Microcycle!).ThenInclude(m => m.Macrocycle)
                .FirstOrDefaultAsync(x => x.SessionSectionId == sectionId &&
                                          x.SessionPart!.TrainingSession!.Microcycle!.Macrocycle!.AthleteId == athleteId, ct);
            if (section is null)
                return ResponseContract<TrainingPlayerSectionDto>.NotFound("El ejercicio no existe o no es tuyo.");
            var session = section.SessionPart!.TrainingSession!;
            if (!IsInProgress(session.Status))
                return ResponseContract<TrainingPlayerSectionDto>.Invalid(
                    IsDone(session.Status) ? ClosedMessage : "Inicia la sesión para registrar tus ejercicios.");

            if (session.PausedAt != null)
                return ResponseContract<TrainingPlayerSectionDto>.Invalid("La sesión está en pausa: reanúdala para seguir registrando.");

            var now = DateTime.Now;
            var rules = await RulesAsync(session.Microcycle!.Macrocycle!.TeamId, athleteId, ct);

            if (dto.Done is null)
            {
                // Deshacer: la tanda vuelve a pendiente sin tiempos ni aciertos.
                section.Status = Pending;
                section.StartTime = null;
                section.EndTime = null;
                section.Hits = null;
                // Solo aciertos: vuelve a reservar el tope completo.
                if (section.PlannedThrows is { } reserved) section.NumberOfThrows = reserved;
            }
            else
            {
                // Bloque teórico: solo se marca hecho después de responder el cuestionario.
                if (dto.Done == true && section.SessionPart.QuizId != null &&
                    !await context.QuizAttempts.AnyAsync(a => a.AthleteId == athleteId &&
                        a.SessionPartId == section.SessionPartId && a.SubmittedAt != null, ct))
                    return ResponseContract<TrainingPlayerSectionDto>.Invalid("Primero responde el cuestionario teórico.");

                // Solo aciertos: los lanzamientos usados salen del tope reservado; al cerrar, la tanda
                // queda con los que usó (así el saldo, el ritmo y la efectividad son los reales).
                var openGoal = OpenGoal(section);
                var cap = section.PlannedThrows ?? section.NumberOfThrows;
                var used = section.NumberOfThrows;
                if (openGoal && dto.Done == true)
                {
                    if (dto.ThrowsUsed is not { } u || u < 1 || u > cap)
                        return ResponseContract<TrainingPlayerSectionDto>.Invalid($"Indica cuántos lanzamientos usaste (de 1 a {cap}).");
                    used = u;
                }

                if (dto.Done == true && dto.Hits is { } hits && (hits < 0 || hits > used))
                    return ResponseContract<TrainingPlayerSectionDto>.Invalid($"Los aciertos deben estar entre 0 y {used}.");

                // Tiempo de ejecución automático: desde la última tanda registrada (o el inicio de la sesión).
                var lastMark = await context.SessionSections.AsNoTracking()
                    .Where(x => x.SessionPart!.TrainingSessionId == session.TrainingSessionId
                                && x.SessionSectionId != section.SessionSectionId && x.EndTime != null)
                    .MaxAsync(x => (DateTime?)x.EndTime, ct);
                var since = new[] { session.StartTime ?? now, lastMark ?? DateTime.MinValue }.Max();
                if (since > now) since = now;
                var elapsed = (int)(now - since).TotalSeconds;

                // Velocidad según el VPM: no se puede marcar como hecha antes del tiempo mínimo.
                var min = MinSeconds(used, rules);
                if (!ByCoach && dto.Done == true && min > 0 && elapsed < min)
                    return ResponseContract<TrainingPlayerSectionDto>.Invalid(
                        $"Vas muy rápido: esta tanda de {used} lanzamientos toma al menos {FormatDuration(min)} " +
                        $"según tu tiempo por bola. Faltan {FormatDuration(min - elapsed)}.");

                if (openGoal)
                {
                    section.PlannedThrows = cap;
                    // Hecha: lo que usó; no hecha: no consumió nada del tope.
                    section.NumberOfThrows = dto.Done == true ? used : cap;
                }
                section.Status = dto.Done == true ? Done : Skipped;
                section.StartTime = since;
                section.EndTime = now;
                section.Hits = dto.Done == true ? dto.Hits : null;
                if (ByCoach && dto.Done == true && dto.Hits != null)
                {
                    // Los contó el entrenador.
                    section.CoachHits = dto.Hits;
                    section.CoachHitsAt = now;
                }
            }
            section.UpdatedAt = now;
            await context.SaveChangesAsync(ct);

            return ResponseContract<TrainingPlayerSectionDto>.Ok(Section(section, rules), "Ejercicio registrado");
        }

        public async Task<ResponseContract<TrainingFinishResultDto>> FinishAsync(
            Guid athleteId, Guid sessionId, FinishTrainingDto dto, TimeZoneInfo zone, CancellationToken ct = default)
        {
            try
            {
                var session = await context.TrainingSessions
                    .Include(s => s.Parts).ThenInclude(p => p.Sections)
                    .Include(s => s.Microcycle!).ThenInclude(m => m.Macrocycle)
                    .FirstOrDefaultAsync(s => s.TrainingSessionId == sessionId &&
                                              s.Microcycle!.Macrocycle!.AthleteId == athleteId, ct);
                if (session is null)
                    return ResponseContract<TrainingFinishResultDto>.NotFound("La sesión no existe o no es tuya.");

                var alreadyDone = IsDone(session.Status);
                if (alreadyDone && !ByCoach)
                    return ResponseContract<TrainingFinishResultDto>.Invalid(ClosedMessage);
                if (!alreadyDone && !IsInProgress(session.Status))
                    return ResponseContract<TrainingFinishResultDto>.Invalid("La sesión no está en curso.");

                if (dto.Rpe is < 1 or > 10)
                    return ResponseContract<TrainingFinishResultDto>.Invalid("El esfuerzo percibido va de 1 a 10.");
                if (dto.Satisfaction is < 1 or > 5)
                    return ResponseContract<TrainingFinishResultDto>.Invalid("Cómo te sentiste va de 1 a 5.");
                if ((dto.Comment ?? "").Length > 1000)
                    return ResponseContract<TrainingFinishResultDto>.Invalid("El comentario no puede superar 1000 caracteres.");
                if (dto.EndFatigue is < 0 or > 10 || dto.AssistantEndFatigue is < 0 or > 10)
                    return ResponseContract<TrainingFinishResultDto>.Invalid("La fatiga va de 0 a 10.");
                if (dto.EndWellbeing is < 1 or > 5 || dto.AssistantEndWellbeing is < 1 or > 5)
                    return ResponseContract<TrainingFinishResultDto>.Invalid("El bienestar va de 1 a 5.");

                if (!alreadyDone)
                {
                    // Fotos de evidencia obligatorias (si el equipo las exige).
                    var settings = await TeamSettingsAsync(session.Microcycle!.Macrocycle!.TeamId, ct);
                    var photos = PhotoSlots(session).Count;
                    if (settings is { RequirePhotos: true } && photos < settings.MinPhotos)
                        return ResponseContract<TrainingFinishResultDto>.Invalid(
                            $"Tu entrenador pide {settings.MinPhotos} {(settings.MinPhotos == 1 ? "foto" : "fotos")} de evidencia para terminar la sesión " +
                            $"(llevas {photos}).");

                    // Si quedó en pausa, la pausa termina con la sesión.
                    ClosePause(session, DateTime.Now);
                    session.Status = "finalizada";
                    session.EndTime = DateTime.Now;
                    session.UpdatedAt = DateTime.Now;
                }
                session.EndFatigueRpe = dto.EndFatigue ?? session.EndFatigueRpe;
                session.EndWellbeing = dto.EndWellbeing ?? session.EndWellbeing;
                session.AssistantEndFatigue = dto.AssistantEndFatigue ?? session.AssistantEndFatigue;
                session.AssistantEndWellbeing = dto.AssistantEndWellbeing ?? session.AssistantEndWellbeing;
                if (dto.Rpe != null || dto.Satisfaction != null || !string.IsNullOrWhiteSpace(dto.Comment))
                {
                    session.AthleteRpe = dto.Rpe ?? session.AthleteRpe;
                    session.AthleteSatisfaction = dto.Satisfaction ?? session.AthleteSatisfaction;
                    session.AthleteFeedback = string.IsNullOrWhiteSpace(dto.Comment) ? session.AthleteFeedback : dto.Comment.Trim();
                    session.FeedbackAt = DateTime.Now;
                }
                await context.SaveChangesAsync(ct);
                // Aviso al entrenador con el resumen y la retroalimentación del atleta.
                if (!alreadyDone && !ByCoach) await notifier.SessionFinishedAsync(session.TrainingSessionId, ct);

                var sections = session.Parts.SelectMany(p => p.Sections).ToList();
                var done = sections.Where(s => Norm(s.Status) == Done).ToList();
                var result = new TrainingFinishResultDto
                {
                    // Sin las pausas: es el tiempo real de trabajo.
                    DurationSeconds = session.StartTime.HasValue && session.EndTime.HasValue
                        ? Math.Max(0, (int)(session.EndTime.Value - session.StartTime.Value).TotalSeconds - session.PausedSeconds)
                        : 0,
                    PausedSeconds = session.PausedSeconds,
                    Blocks = BlockResults(session),
                    SectionsDone = done.Count,
                    SectionsSkipped = sections.Count - done.Count,
                    ThrowsDone = done.Sum(s => s.NumberOfThrows),
                    ThrowsPlanned = sections.Sum(s => s.PlannedThrows ?? s.NumberOfThrows),
                    XpEarned = done.Count * XpPerSection + XpPerSession,
                    Streak = await BuildStreakAsync(athleteId, zone, ct),
                    Hits = done.Where(s => s.Hits != null).Sum(s => s.Hits!.Value),
                    HitsThrows = done.Where(s => s.Hits != null).Sum(s => s.NumberOfThrows),
                };
                if (result.HitsThrows > 0)
                    result.Effectiveness = Math.Round(result.Hits * 100.0 / result.HitsThrows, 1);
                return ResponseContract<TrainingFinishResultDto>.Ok(result, "¡Sesión terminada!");
            }
            catch (Exception e)
            {
                logger.LogError(e, "Error al terminar la sesión {Session}", sessionId);
                return ResponseContract<TrainingFinishResultDto>.Fail("No se pudo terminar la sesión.");
            }
        }

        // ══════════════════════════════════════════════════════════════
        // FOTOS DE EVIDENCIA
        // ══════════════════════════════════════════════════════════════

        public async Task<ResponseContract<TrainingPlayerDto>> UploadPhotoAsync(
            Guid athleteId, Guid sessionId, IFormFile file, TimeZoneInfo zone, CancellationToken ct = default)
        {
            var session = await context.TrainingSessions
                .Include(s => s.Microcycle)
                .FirstOrDefaultAsync(s => s.TrainingSessionId == sessionId &&
                                          s.Microcycle!.Macrocycle!.AthleteId == athleteId, ct);
            if (session is null) return ResponseContract<TrainingPlayerDto>.NotFound("La sesión no existe o no es tuya.");
            if (!CanRecord(session.Status))
                return ResponseContract<TrainingPlayerDto>.Invalid(
                    IsDone(session.Status) ? ClosedMessage : "Inicia la sesión para subir fotos de evidencia.");
            if (file is null || file.Length == 0) return ResponseContract<TrainingPlayerDto>.Invalid("La foto está vacía.");
            if (file.Length > 8 * 1024 * 1024) return ResponseContract<TrainingPlayerDto>.Invalid("La foto no puede pesar más de 8 MB.");

            var used = PhotoSlots(session).Select(p => p.Slot).ToHashSet();
            var slot = Enumerable.Range(1, 4).FirstOrDefault(i => !used.Contains(i));
            if (slot == 0) return ResponseContract<TrainingPlayerDto>.Invalid("Ya subiste las 4 fotos permitidas. Borra una para cambiarla.");

            string path;
            try
            {
                path = await fileStorage.SaveFileAsync(file, $"sessions/{sessionId}");
            }
            catch (ArgumentException e)
            {
                return ResponseContract<TrainingPlayerDto>.Invalid(e.Message);
            }
            switch (slot)
            {
                case 1: session.PhotoEvidence1 = path; break;
                case 2: session.PhotoEvidence2 = path; break;
                case 3: session.PhotoEvidence3 = path; break;
                default: session.PhotoEvidence4 = path; break;
            }
            session.UpdatedAt = DateTime.Now;
            await context.SaveChangesAsync(ct);
            return ResponseContract<TrainingPlayerDto>.Ok((await PlayerAsync(athleteId, sessionId, zone, ct))!, "Foto subida");
        }

        public async Task<ResponseContract<TrainingPlayerDto>> DeletePhotoAsync(
            Guid athleteId, Guid sessionId, int slot, TimeZoneInfo zone, CancellationToken ct = default)
        {
            var session = await context.TrainingSessions
                .FirstOrDefaultAsync(s => s.TrainingSessionId == sessionId &&
                                          s.Microcycle!.Macrocycle!.AthleteId == athleteId, ct);
            if (session is null) return ResponseContract<TrainingPlayerDto>.NotFound("La sesión no existe o no es tuya.");
            if (!CanRecord(session.Status)) return ResponseContract<TrainingPlayerDto>.Invalid(ClosedMessage);
            var path = slot switch
            {
                1 => session.PhotoEvidence1,
                2 => session.PhotoEvidence2,
                3 => session.PhotoEvidence3,
                4 => session.PhotoEvidence4,
                _ => null,
            };
            if (path is null) return ResponseContract<TrainingPlayerDto>.NotFound("No hay foto en esa posición.");
            await fileStorage.DeleteFileAsync(path);
            switch (slot)
            {
                case 1: session.PhotoEvidence1 = null; break;
                case 2: session.PhotoEvidence2 = null; break;
                case 3: session.PhotoEvidence3 = null; break;
                default: session.PhotoEvidence4 = null; break;
            }
            await context.SaveChangesAsync(ct);
            return ResponseContract<TrainingPlayerDto>.Ok((await PlayerAsync(athleteId, sessionId, zone, ct))!, "Foto eliminada");
        }

        // ══════════════════════════════════════════════════════════════
        // RPE Y FOTO DE CADA BLOQUE
        // ══════════════════════════════════════════════════════════════

        private Task<SessionPart?> PartAsync(Guid athleteId, Guid partId, CancellationToken ct) =>
            context.SessionParts
                .Include(p => p.TrainingSession)
                .FirstOrDefaultAsync(p => p.SessionPartId == partId &&
                                          p.TrainingSession!.Microcycle!.Macrocycle!.AthleteId == athleteId, ct);

        public async Task<ResponseContract<TrainingPlayerDto>> SetPartRpeAsync(
            Guid athleteId, Guid partId, PartRpeDto dto, TimeZoneInfo zone, CancellationToken ct = default)
        {
            if (dto.Rpe is < 0 or > 10)
                return ResponseContract<TrainingPlayerDto>.Invalid("El RPE debe estar entre 0 y 10.");
            if (dto.Score is < 1 or > 5)
                return ResponseContract<TrainingPlayerDto>.Invalid("Cómo te salió el bloque va de 1 a 5.");
            var part = await PartAsync(athleteId, partId, ct);
            if (part is null) return ResponseContract<TrainingPlayerDto>.NotFound("El bloque no existe o no es tuyo.");
            if (!CanRecord(part.TrainingSession!.Status))
                return ResponseContract<TrainingPlayerDto>.Invalid(
                    IsDone(part.TrainingSession.Status) ? ClosedMessage : "Inicia la sesión para registrar el RPE del bloque.");
            part.AthleteRpe = dto.Rpe;
            if (dto.Score != null) part.AthleteScore = dto.Score;
            part.RpeAt = DateTime.Now;
            await context.SaveChangesAsync(ct);
            return ResponseContract<TrainingPlayerDto>.Ok(
                (await PlayerAsync(athleteId, part.TrainingSessionId, zone, ct))!, "RPE del bloque guardado");
        }

        public async Task<ResponseContract<TrainingPlayerDto>> UploadPartPhotoAsync(
            Guid athleteId, Guid partId, IFormFile file, TimeZoneInfo zone, CancellationToken ct = default)
        {
            var part = await PartAsync(athleteId, partId, ct);
            if (part is null) return ResponseContract<TrainingPlayerDto>.NotFound("El bloque no existe o no es tuyo.");
            if (!CanRecord(part.TrainingSession!.Status))
                return ResponseContract<TrainingPlayerDto>.Invalid(
                    IsDone(part.TrainingSession.Status) ? ClosedMessage : "Inicia la sesión para subir fotos de evidencia.");
            if (file is null || file.Length == 0) return ResponseContract<TrainingPlayerDto>.Invalid("La foto está vacía.");
            if (file.Length > 8 * 1024 * 1024) return ResponseContract<TrainingPlayerDto>.Invalid("La foto no puede pesar más de 8 MB.");

            string path;
            try
            {
                path = await fileStorage.SaveFileAsync(file, $"sessions/{part.TrainingSessionId}/parts");
            }
            catch (ArgumentException e)
            {
                return ResponseContract<TrainingPlayerDto>.Invalid(e.Message);
            }
            // Una foto por bloque: la nueva reemplaza a la anterior.
            if (!string.IsNullOrWhiteSpace(part.PhotoEvidence)) await fileStorage.DeleteFileAsync(part.PhotoEvidence);
            part.PhotoEvidence = path;
            await context.SaveChangesAsync(ct);
            return ResponseContract<TrainingPlayerDto>.Ok(
                (await PlayerAsync(athleteId, part.TrainingSessionId, zone, ct))!, "Foto del bloque subida");
        }

        public async Task<ResponseContract<TrainingPlayerDto>> DeletePartPhotoAsync(
            Guid athleteId, Guid partId, TimeZoneInfo zone, CancellationToken ct = default)
        {
            var part = await PartAsync(athleteId, partId, ct);
            if (part is null) return ResponseContract<TrainingPlayerDto>.NotFound("El bloque no existe o no es tuyo.");
            if (!CanRecord(part.TrainingSession!.Status)) return ResponseContract<TrainingPlayerDto>.Invalid(ClosedMessage);
            if (string.IsNullOrWhiteSpace(part.PhotoEvidence))
                return ResponseContract<TrainingPlayerDto>.NotFound("El bloque no tiene foto.");
            await fileStorage.DeleteFileAsync(part.PhotoEvidence);
            part.PhotoEvidence = null;
            await context.SaveChangesAsync(ct);
            return ResponseContract<TrainingPlayerDto>.Ok(
                (await PlayerAsync(athleteId, part.TrainingSessionId, zone, ct))!, "Foto del bloque eliminada");
        }

        private static TrainingPlayerSectionDto WithQuiz(
            TrainingPlayerSectionDto dto, SessionPart part, Dictionary<Guid, string> titles, List<QuizAttempt> attempts)
        {
            if (part.QuizId is not { } quizId) return dto;
            var attempt = attempts.Where(a => a.SessionPartId == part.SessionPartId).OrderByDescending(a => a.SubmittedAt).FirstOrDefault();
            dto.QuizPartId = part.SessionPartId;
            dto.QuizTitle = titles.GetValueOrDefault(quizId) ?? part.Name;
            dto.QuizStatus = attempt?.Status;
            dto.QuizPercent = attempt?.Percent;
            dto.MinSeconds = 0;
            return dto;
        }

        private static int SinceLastMark(TrainingSession s)
        {
            if (!IsInProgress(s.Status) || s.StartTime is null) return 0;
            var lastEnd = s.Parts.SelectMany(p => p.Sections).Max(x => x.EndTime);
            var since = lastEnd is { } e && e > s.StartTime.Value ? e : s.StartTime.Value;
            return Math.Max(0, (int)(DateTime.Now - since).TotalSeconds);
        }

        private static List<TrainingPhotoDto> PhotoSlots(TrainingSession s)
        {
            var list = new List<TrainingPhotoDto>();
            void Add(int slot, string? url)
            {
                if (!string.IsNullOrWhiteSpace(url)) list.Add(new TrainingPhotoDto { Slot = slot, Url = url });
            }
            Add(1, s.PhotoEvidence1);
            Add(2, s.PhotoEvidence2);
            Add(3, s.PhotoEvidence3);
            Add(4, s.PhotoEvidence4);
            return list;
        }

        // ══════════════════════════════════════════════════════════════
        // REGLAS, TIEMPOS Y UBICACIÓN
        // ══════════════════════════════════════════════════════════════

        private Task<TeamTrainingSettings?> TeamSettingsAsync(Guid teamId, CancellationToken ct) =>
            context.TeamTrainingSettings.AsNoTracking().FirstOrDefaultAsync(s => s.TeamId == teamId, ct);

        private async Task<TrainingRulesDto> RulesAsync(Guid teamId, Guid athleteId, CancellationToken ct)
        {
            var s = await TeamSettingsAsync(teamId, ct);
            var spb = await context.AthleteVpms.AsNoTracking()
                .Where(v => v.AthleteId == athleteId)
                .Select(v => v.SecondsPerBall)
                .FirstOrDefaultAsync(ct);
            return new TrainingRulesDto
            {
                RequireLocation = s?.RequireLocation == true && s.VenueLatitude != null && s.VenueLongitude != null,
                VenueName = s?.VenueName,
                VenueRadiusMeters = s?.VenueRadiusMeters ?? 150,
                RequirePhotos = s?.RequirePhotos == true,
                MinPhotos = s?.RequirePhotos == true ? s.MinPhotos : 0,
                EnforcePace = s?.EnforcePace ?? true,
                SecondsPerBall = spb,
            };
        }

        /// <summary>ES: Tiempo mínimo de una tanda: lanzamientos × segundos por bola (con 10 % de margen).</summary>
        private static int MinSeconds(int throws, TrainingRulesDto rules) =>
            rules.EnforcePace && rules.SecondsPerBall is > 0 && throws > 0
                ? (int)Math.Floor(throws * rules.SecondsPerBall.Value * 0.9)
                : 0;

        private DateTime Today(TimeZoneInfo zone) => TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), zone).Date;

        /// <summary>ES: Distancia en metros entre dos puntos (fórmula del haversine).</summary>
        private static double DistanceMeters(double lat1, double lng1, double lat2, double lng2)
        {
            const double R = 6371000;
            double Rad(double d) => d * Math.PI / 180;
            var dLat = Rad(lat2 - lat1);
            var dLng = Rad(lng2 - lng1);
            var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                    Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) * Math.Sin(dLng / 2) * Math.Sin(dLng / 2);
            return 2 * R * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        }

        private static string FormatDistance(double m) => m >= 1000 ? $"{m / 1000:0.#} km" : $"{Math.Round(m)} m";

        private static string FormatDuration(int seconds) =>
            seconds >= 60 ? $"{seconds / 60} min {seconds % 60:00} s" : $"{seconds} s";

        private async Task<TrainingPlayerDto?> PlayerAsync(Guid athleteId, Guid sessionId, TimeZoneInfo zone, CancellationToken ct)
        {
            var s = await context.TrainingSessions.AsNoTracking()
                .Include(x => x.Parts).ThenInclude(p => p.Sections)
                .Include(x => x.Microcycle!).ThenInclude(m => m.Macrocycle)
                .AsSplitQuery()
                .FirstOrDefaultAsync(x => x.TrainingSessionId == sessionId &&
                                          x.Microcycle!.Macrocycle!.AthleteId == athleteId, ct);
            if (s is null) return null;

            var rules = await RulesAsync(s.Microcycle!.Macrocycle!.TeamId, athleteId, ct);
            var date = s.Microcycle!.StartDate.Date.AddDays(DayOffset(s.DayOfWeek));

            // Sesiones del mismo día (en orden) para mostrar "Sesión 2 de 2".
            var siblings = (await context.TrainingSessions.AsNoTracking()
                    .Where(x => x.MicrocycleId == s.MicrocycleId && x.DayOfWeek == s.DayOfWeek && x.Status != "cancelada")
                    .Select(x => new { x.TrainingSessionId, x.ScheduledTime, x.CreatedAt })
                    .ToListAsync(ct))
                .OrderBy(x => SessionTime.SortKey(x.ScheduledTime)).ThenBy(x => x.CreatedAt)
                .Select(x => x.TrainingSessionId)
                .ToList();

            // Bloques teóricos: título del cuestionario y resultado del atleta.
            var quizParts = s.Parts.Where(p => p.QuizId != null).ToList();
            var quizIds = quizParts.Select(p => p.QuizId!.Value).ToList();
            var partIds = quizParts.Select(p => (Guid?)p.SessionPartId).ToList();
            var quizTitles = await context.Quizzes.AsNoTracking()
                .Where(q => quizIds.Contains(q.QuizId))
                .ToDictionaryAsync(q => q.QuizId, q => q.Title, ct);
            var quizAttempts = await context.QuizAttempts.AsNoTracking()
                .Where(a => a.AthleteId == athleteId && partIds.Contains(a.SessionPartId) && a.SubmittedAt != null)
                .ToListAsync(ct);

            // Tiempo de trabajo: sin las pausas (ni la que esté en curso).
            var paused = s.PausedSeconds + (s.PausedAt is { } pa ? (int)(DateTime.Now - pa).TotalSeconds : 0);
            var elapsed = s.StartTime is null ? 0
                : IsDone(s.Status) && s.EndTime.HasValue ? (int)(s.EndTime.Value - s.StartTime.Value).TotalSeconds - s.PausedSeconds
                : (int)((s.PausedAt ?? DateTime.Now) - s.StartTime.Value).TotalSeconds - s.PausedSeconds;

            // Bloque que se viene quedando atrás en la semana: si el atleta no eligió otro orden, va primero.
            LaggingBlockDto? lagging = null;
            if (!IsDone(s.Status))
            {
                try
                {
                    lagging = await LaggingAsync(s, ct);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    // Es solo una sugerencia: si falla, la sesión se abre igual.
                    logger.LogWarning(e, "No se pudo calcular el bloque rezagado de la sesión {Session}", s.TrainingSessionId);
                }
            }
            var chosenOrder = s.Parts.Any(p => p.PlayOrder != null);
            int OrderOf(SessionPart p) =>
                chosenOrder ? p.PlayOrder ?? 1000 + p.Order
                : lagging != null && p.SessionPartId == lagging.SessionPartId ? -1 : p.Order;
            var team = await context.Teams.AsNoTracking()
                .Where(t => t.TeamId == s.Microcycle!.Macrocycle!.TeamId).Select(t => t.Bc3).FirstOrDefaultAsync(ct);

            var player = new TrainingPlayerDto
            {
                TrainingSessionId = s.TrainingSessionId,
                Date = s.Microcycle!.StartDate.Date.AddDays(DayOffset(s.DayOfWeek)),
                DayOfWeek = s.DayOfWeek,
                MacrocycleName = s.Microcycle.Macrocycle?.Name ?? string.Empty,
                ScheduledTime = SessionTime.Normalize(s.ScheduledTime),
                DayIndex = siblings.IndexOf(s.TrainingSessionId) + 1,
                DayCount = Math.Max(1, siblings.Count),
                MicrocycleNumber = s.Microcycle.Number,
                MicrocycleType = s.Microcycle.Type,
                Status = s.Status,
                PlannedDuration = s.Duration,
                ElapsedSeconds = Math.Max(0, elapsed),
                TotalThrows = s.Parts.SelectMany(p => p.Sections).Sum(x => x.NumberOfThrows),
                Parts = s.Parts.OrderBy(OrderOf).ThenBy(p => p.Order).Select(p => new TrainingPlayerPartDto
                {
                    SessionPartId = p.SessionPartId,
                    Name = p.Name,
                    Order = p.Order,
                    Sections = p.Sections
                        .OrderBy(x => x.CreatedAt)
                        .ThenBy(x => x.Name)
                        .Select(x => WithQuiz(Section(x, rules), p, quizTitles, quizAttempts))
                        .ToList(),
                    DurationSeconds = p.Sections
                        .Where(x => x.StartTime != null && x.EndTime != null)
                        .Sum(x => Math.Max(0, (int)(x.EndTime!.Value - x.StartTime!.Value).TotalSeconds)),
                    Rpe = p.AthleteRpe,
                    PhotoUrl = p.PhotoEvidence,
                    Score = p.AthleteScore,
                }).ToList(),
                StartFatigueRpe = s.StartFatigueRpe,
                StartWellbeing = s.StartWellbeing,
                IsPaused = s.PausedAt != null && IsInProgress(s.Status),
                PausedSeconds = Math.Max(0, paused),
                Lagging = lagging,
                AskAssistant = team == true,
                IsToday = date == Today(zone),
                SinceLastMarkSeconds = SinceLastMark(s),
                Rules = rules,
                Photos = PhotoSlots(s),
                Feedback = s.FeedbackAt is null ? null : new TrainingFeedbackDto
                {
                    StartFatigueRpe = s.StartFatigueRpe,
                    Rpe = s.AthleteRpe,
                    Satisfaction = s.AthleteSatisfaction,
                    Comment = s.AthleteFeedback,
                    At = s.FeedbackAt,
                },
            };
            await WithBasePlaysAsync(player, ct);
            return player;
        }

        /// <summary>
        /// ES: Tandas sin jugada propia de un ejercicio del Modelo COA: muestran la jugada que el
        /// administrador definió para ese ejercicio en el back office.
        /// </summary>
        private async Task WithBasePlaysAsync(TrainingPlayerDto player, CancellationToken ct)
        {
            try
            {
                var missing = player.Parts.SelectMany(p => p.Sections).Any(x => x.PlayJson == null);
                if (!missing) return;
                var plays = await Planning.ExerciseBankService.BasePlaysAsync(context, ct);
                if (plays.Count == 0) return;
                var names = await catalog.GetNamesAsync(ct);
                static string N(string? v) => (v ?? "").Trim().ToLowerInvariant();
                foreach (var part in player.Parts)
                {
                    // El bloque lleva el nombre vigente del componente (o el original).
                    var key = Planning.MicroTemplateCatalog.ComponentKeys.FirstOrDefault(k =>
                        N(names.Component(k)) == N(part.Name) ||
                        N(Planning.MicroTemplateCatalog.ComponentNames.GetValueOrDefault(k)) == N(part.Name));
                    foreach (var x in part.Sections.Where(x => x.PlayJson == null))
                    {
                        var code = Planning.MicroPlanService.SplitSectionName(x.Name).Code;
                        if (code.Length == 0) continue;
                        if (key != null && plays.TryGetValue((key, code), out var json))
                        {
                            x.PlayJson = json;
                            continue;
                        }
                        // Sin bloque reconocido: solo si el código es de un único componente.
                        var matches = plays.Where(kv => kv.Key.Code == code).ToList();
                        if (key == null && matches.Count == 1) x.PlayJson = matches[0].Value;
                    }
                }
            }
            catch (Exception e)
            {
                // La animación genérica sirve igual: no se interrumpe el entrenamiento.
                logger.LogWarning(e, "No se pudieron leer las jugadas del Modelo COA");
            }
        }

        // ══════════════════════════════════════════════════════════════
        // EJECUCIÓN ADAPTATIVA: ORDEN, PAUSAS, BLOQUE REZAGADO
        // ══════════════════════════════════════════════════════════════

        public async Task<ResponseContract<TrainingPlayerDto>> SetOrderAsync(
            Guid athleteId, Guid sessionId, PartOrderDto dto, TimeZoneInfo zone, CancellationToken ct = default)
        {
            var session = await context.TrainingSessions.AsNoTracking()
                .FirstOrDefaultAsync(s => s.TrainingSessionId == sessionId &&
                                          s.Microcycle!.Macrocycle!.AthleteId == athleteId, ct);
            if (session is null) return ResponseContract<TrainingPlayerDto>.NotFound("La sesión no existe o no es tuya.");
            if (IsDone(session.Status)) return ResponseContract<TrainingPlayerDto>.Invalid(ClosedMessage);
            if (dto.PartIds.Count == 0) return ResponseContract<TrainingPlayerDto>.Invalid("Indica el orden de los bloques.");
            await ApplyOrderAsync(sessionId, dto.PartIds, ct);
            await context.SaveChangesAsync(ct);
            return ResponseContract<TrainingPlayerDto>.Ok((await PlayerAsync(athleteId, sessionId, zone, ct))!, "Orden actualizado");
        }

        public async Task<ResponseContract<TrainingPlayerDto>> PauseAsync(
            Guid athleteId, Guid sessionId, bool pause, TimeZoneInfo zone, CancellationToken ct = default)
        {
            var session = await context.TrainingSessions
                .FirstOrDefaultAsync(s => s.TrainingSessionId == sessionId &&
                                          s.Microcycle!.Macrocycle!.AthleteId == athleteId, ct);
            if (session is null) return ResponseContract<TrainingPlayerDto>.NotFound("La sesión no existe o no es tuya.");
            if (!IsInProgress(session.Status)) return ResponseContract<TrainingPlayerDto>.Invalid("La sesión no está en curso.");
            var now = DateTime.Now;
            if (pause) session.PausedAt ??= now;
            else ClosePause(session, now);
            session.UpdatedAt = now;
            await context.SaveChangesAsync(ct);
            return ResponseContract<TrainingPlayerDto>.Ok((await PlayerAsync(athleteId, sessionId, zone, ct))!,
                pause ? "Sesión en pausa" : "Sesión reanudada");
        }

        /// <summary>ES: Cierra la pausa en curso sumando su duración.</summary>
        private static void ClosePause(TrainingSession session, DateTime now)
        {
            if (session.PausedAt is not { } at) return;
            session.PausedSeconds += Math.Max(0, (int)(now - at).TotalSeconds);
            session.PausedAt = null;
        }

        /// <summary>
        /// ES: Guarda el orden elegido. Los bloques que ya tienen tandas registradas conservan su lugar
        /// al principio (ya se hicieron); los demás siguen el orden pedido.
        /// </summary>
        private async Task ApplyOrderAsync(Guid sessionId, IReadOnlyList<Guid> partIds, CancellationToken ct)
        {
            var parts = await context.SessionParts.Include(p => p.Sections)
                .Where(p => p.TrainingSessionId == sessionId).ToListAsync(ct);
            int Current(SessionPart p) => p.PlayOrder ?? p.Order;
            var started = parts.Where(p => p.Sections.Any(x => Norm(x.Status) != Pending)).OrderBy(Current).ToList();
            var rest = parts.Except(started)
                .OrderBy(p => { var i = partIds.ToList().IndexOf(p.SessionPartId); return i < 0 ? int.MaxValue : i; })
                .ThenBy(Current)
                .ToList();
            var order = 1;
            foreach (var p in started.Concat(rest)) p.PlayOrder = order++;
        }

        /// <summary>
        /// ES: Componente que se viene quedando atrás: en las sesiones terminadas de la semana se compara lo
        /// hecho con lo planificado por bloque; el de menor cumplimiento (si está bajo el 80 %) se prioriza.
        /// </summary>
        private async Task<LaggingBlockDto?> LaggingAsync(TrainingSession s, CancellationToken ct)
        {
            // Ejercicios planos y se agrupan en memoria: MySQL no traduce bien la suma por bloque
            // dentro de un SelectMany (subconsulta correlacionada).
            var rows = await context.SessionSections.AsNoTracking()
                .Where(y => y.SessionPart!.QuizId == null &&
                            y.SessionPart.TrainingSession!.MicrocycleId == s.MicrocycleId &&
                            y.SessionPart.TrainingSessionId != s.TrainingSessionId &&
                            (y.SessionPart.TrainingSession.Status == "finalizada" ||
                             y.SessionPart.TrainingSession.Status == "terminada"))
                .Select(y => new
                {
                    y.SessionPartId,
                    PartName = y.SessionPart!.Name,
                    y.PlannedThrows,
                    y.NumberOfThrows,
                    y.Status,
                })
                .ToListAsync(ct);
            if (rows.Count == 0) return null;
            var week = rows.GroupBy(r => r.SessionPartId).Select(g => new
            {
                Name = g.First().PartName,
                Planned = g.Sum(y => y.PlannedThrows ?? y.NumberOfThrows),
                Done = g.Where(y => Norm(y.Status) == Done).Sum(y => y.NumberOfThrows),
            }).ToList();
            var byName = week.GroupBy(w => Norm(w.Name)).ToDictionary(g => g.Key, g => new
            {
                Planned = g.Sum(x => x.Planned),
                Done = g.Sum(x => x.Done),
                Incomplete = g.Count(x => x.Planned > 0 && x.Done < x.Planned * 0.9),
            });
            return s.Parts.Where(p => p.QuizId == null && byName.ContainsKey(Norm(p.Name)))
                .Select(p => (Part: p, Stat: byName[Norm(p.Name)]))
                .Where(x => x.Stat.Planned > 0)
                .Select(x => new LaggingBlockDto
                {
                    SessionPartId = x.Part.SessionPartId,
                    Name = x.Part.Name,
                    WeekPercent = Math.Round(x.Stat.Done * 100.0 / x.Stat.Planned, 1),
                    IncompleteSessions = x.Stat.Incomplete,
                })
                .Where(x => x.WeekPercent < 80)
                .OrderBy(x => x.WeekPercent)
                .FirstOrDefault();
        }

        /// <summary>ES: Planificado vs. ejecutado de cada bloque práctico.</summary>
        private static List<TrainingBlockResultDto> BlockResults(TrainingSession session) =>
            session.Parts.Where(p => p.QuizId == null)
                .OrderBy(p => p.PlayOrder ?? p.Order)
                .Select(p =>
                {
                    var done = p.Sections.Where(x => Norm(x.Status) == Done).ToList();
                    var withGoal = done.Where(x => x.MinHits is > 0 || (OpenGoal(x))).ToList();
                    return new TrainingBlockResultDto
                    {
                        Name = p.Name,
                        ThrowsPlanned = p.Sections.Sum(x => x.PlannedThrows ?? x.NumberOfThrows),
                        ThrowsDone = done.Sum(x => x.NumberOfThrows),
                        Hits = done.Where(x => x.Hits != null).Sum(x => x.Hits!.Value),
                        HitsThrows = done.Where(x => x.Hits != null).Sum(x => x.NumberOfThrows),
                        GoalSets = withGoal.Count,
                        GoalSetsMet = withGoal.Count(x => x.Hits != null &&
                            x.Hits >= (OpenGoal(x) ? x.TargetHits : x.MinHits)),
                    };
                })
                .ToList();

        private static TrainingPlayerSectionDto Section(SessionSection x, TrainingRulesDto rules) => new()
        {
            Hits = x.Hits,
            StartedAt = x.StartTime,
            EndedAt = x.EndTime,
            DurationSeconds = x.StartTime != null && x.EndTime != null
                ? Math.Max(0, (int)(x.EndTime.Value - x.StartTime.Value).TotalSeconds)
                : null,
            // Solo aciertos: el ritmo se valida con los lanzamientos que use, no con el tope.
            MinSeconds = OpenGoal(x) ? 0 : MinSeconds(x.NumberOfThrows, rules),
            SessionSectionId = x.SessionSectionId,
            Name = x.Name,
            Throws = x.NumberOfThrows,
            OwnDiagonal = x.IsOwnDiagonal,
            Observation = x.Observation,
            Modality = x.Modality,
            Box = x.Box,
            BallColor = x.BallColor,
            Distance = x.Distance,
            RightHandPercent = x.RightHandPercent,
            Meters = x.Meters,
            Status = Norm(x.Status) is Done or Skipped ? Norm(x.Status) : Pending,
            SetGroupId = x.SetGroupId,
            SetIndex = x.SetIndex,
            SetCount = x.SetCount,
            JackX = x.JackX,
            JackY = x.JackY,
            PlayJson = x.PlayJson,
            GoalMode = x.GoalMode,
            MinHits = x.MinHits,
            TargetHits = x.TargetHits,
            PlannedThrows = x.PlannedThrows,
        };

        private static int DayOffset(string? day) => (day ?? "").Trim().ToLowerInvariant() switch
        {
            "lunes" => 0,
            "martes" => 1,
            "miercoles" or "miércoles" => 2,
            "jueves" => 3,
            "viernes" => 4,
            "sabado" or "sábado" => 5,
            "domingo" => 6,
            _ => 0,
        };
    }
}
