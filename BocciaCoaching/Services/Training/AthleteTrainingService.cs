using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Session;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Training
{
    public interface IAthleteTrainingService
    {
        Task<ResponseContract<TrainingStreakDto>> GetStreakAsync(Guid athleteId, TimeZoneInfo zone, CancellationToken ct = default);
        Task<ResponseContract<TrainingPlayerDto>> GetSessionAsync(Guid athleteId, Guid sessionId, CancellationToken ct = default);
        Task<ResponseContract<TrainingPlayerDto>> StartAsync(Guid athleteId, Guid sessionId, CancellationToken ct = default);
        Task<ResponseContract<TrainingPlayerSectionDto>> SetSectionAsync(Guid athleteId, Guid sectionId, TrainingSectionResultDto dto, CancellationToken ct = default);
        Task<ResponseContract<TrainingFinishResultDto>> FinishAsync(Guid athleteId, Guid sessionId, TimeZoneInfo zone, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Modo entrenamiento del atleta: inicia o retoma su sesión, marca cada ejercicio como hecho
    /// o no hecho, la termina y calcula su racha (sesiones programadas cumplidas seguidas) y su XP.
    /// El atleta siempre es el del token: solo puede tocar sus propias sesiones.
    /// </summary>
    public sealed class AthleteTrainingService(
        ApplicationDbContext context,
        TimeProvider timeProvider,
        ILogger<AthleteTrainingService> logger) : IAthleteTrainingService
    {
        public const string Pending = "pendiente";
        public const string Done = "terminada";
        public const string Skipped = "no_realizada";
        private const int XpPerSection = 10;
        private const int XpPerSession = 50;
        private const int XpPerLevel = 500;

        private static bool IsDone(string? status) => Norm(status) is "terminada" or "finalizada";
        private static bool IsCancelled(string? status) => Norm(status) == "cancelada";
        private static bool IsInProgress(string? status) => Norm(status) == "en_proceso";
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
                })
                .ToListAsync(ct);

            var sessions = rows.Where(r => !IsCancelled(r.Status)).OrderBy(r => r.Date).ThenBy(r => r.MicroNumber).ToList();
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

        public async Task<ResponseContract<TrainingPlayerDto>> GetSessionAsync(Guid athleteId, Guid sessionId, CancellationToken ct = default)
        {
            var player = await PlayerAsync(athleteId, sessionId, ct);
            return player is null
                ? ResponseContract<TrainingPlayerDto>.NotFound("La sesión no existe o no es tuya.")
                : ResponseContract<TrainingPlayerDto>.Ok(player);
        }

        public async Task<ResponseContract<TrainingPlayerDto>> StartAsync(Guid athleteId, Guid sessionId, CancellationToken ct = default)
        {
            var session = await context.TrainingSessions
                .FirstOrDefaultAsync(s => s.TrainingSessionId == sessionId &&
                                          s.Microcycle!.Macrocycle!.AthleteId == athleteId, ct);
            if (session is null)
                return ResponseContract<TrainingPlayerDto>.NotFound("La sesión no existe o no es tuya.");
            if (IsCancelled(session.Status))
                return ResponseContract<TrainingPlayerDto>.Invalid("Esta sesión fue cancelada por tu entrenador.");

            if (Norm(session.Status) is "programada" or "")
            {
                session.Status = "en_proceso";
                session.StartTime = DateTime.Now;
                session.UpdatedAt = DateTime.Now;
                await context.SaveChangesAsync(ct);
            }
            else if (IsInProgress(session.Status) && session.StartTime is null)
            {
                session.StartTime = DateTime.Now;
                await context.SaveChangesAsync(ct);
            }

            var player = await PlayerAsync(athleteId, sessionId, ct);
            return ResponseContract<TrainingPlayerDto>.Ok(player!, IsInProgress(session.Status) ? "¡A entrenar!" : "Sesión");
        }

        public async Task<ResponseContract<TrainingPlayerSectionDto>> SetSectionAsync(
            Guid athleteId, Guid sectionId, TrainingSectionResultDto dto, CancellationToken ct = default)
        {
            var section = await context.SessionSections
                .Include(x => x.SessionPart!).ThenInclude(p => p.TrainingSession)
                .FirstOrDefaultAsync(x => x.SessionSectionId == sectionId &&
                                          x.SessionPart!.TrainingSession!.Microcycle!.Macrocycle!.AthleteId == athleteId, ct);
            if (section is null)
                return ResponseContract<TrainingPlayerSectionDto>.NotFound("El ejercicio no existe o no es tuyo.");
            if (!IsInProgress(section.SessionPart?.TrainingSession?.Status))
                return ResponseContract<TrainingPlayerSectionDto>.Invalid("Inicia la sesión para registrar tus ejercicios.");

            section.Status = dto.Done switch
            {
                true => Done,
                false => Skipped,
                null => Pending,
            };
            section.EndTime = dto.Done is null ? null : DateTime.Now;
            section.UpdatedAt = DateTime.Now;
            await context.SaveChangesAsync(ct);

            return ResponseContract<TrainingPlayerSectionDto>.Ok(Section(section), "Ejercicio registrado");
        }

        public async Task<ResponseContract<TrainingFinishResultDto>> FinishAsync(Guid athleteId, Guid sessionId, TimeZoneInfo zone, CancellationToken ct = default)
        {
            try
            {
                var session = await context.TrainingSessions
                    .Include(s => s.Parts).ThenInclude(p => p.Sections)
                    .FirstOrDefaultAsync(s => s.TrainingSessionId == sessionId &&
                                              s.Microcycle!.Macrocycle!.AthleteId == athleteId, ct);
                if (session is null)
                    return ResponseContract<TrainingFinishResultDto>.NotFound("La sesión no existe o no es tuya.");

                var alreadyDone = IsDone(session.Status);
                if (!alreadyDone && !IsInProgress(session.Status))
                    return ResponseContract<TrainingFinishResultDto>.Invalid("La sesión no está en curso.");

                if (!alreadyDone)
                {
                    session.Status = "finalizada";
                    session.EndTime = DateTime.Now;
                    session.UpdatedAt = DateTime.Now;
                    await context.SaveChangesAsync(ct);
                }

                var sections = session.Parts.SelectMany(p => p.Sections).ToList();
                var done = sections.Where(s => Norm(s.Status) == Done).ToList();
                var result = new TrainingFinishResultDto
                {
                    DurationSeconds = session.StartTime.HasValue && session.EndTime.HasValue
                        ? Math.Max(0, (int)(session.EndTime.Value - session.StartTime.Value).TotalSeconds)
                        : 0,
                    SectionsDone = done.Count,
                    SectionsSkipped = sections.Count - done.Count,
                    ThrowsDone = done.Sum(s => s.NumberOfThrows),
                    ThrowsPlanned = sections.Sum(s => s.NumberOfThrows),
                    XpEarned = done.Count * XpPerSection + XpPerSession,
                    Streak = await BuildStreakAsync(athleteId, zone, ct),
                };
                return ResponseContract<TrainingFinishResultDto>.Ok(result, "¡Sesión terminada!");
            }
            catch (Exception e)
            {
                logger.LogError(e, "Error al terminar la sesión {Session}", sessionId);
                return ResponseContract<TrainingFinishResultDto>.Fail("No se pudo terminar la sesión.");
            }
        }

        private async Task<TrainingPlayerDto?> PlayerAsync(Guid athleteId, Guid sessionId, CancellationToken ct)
        {
            var s = await context.TrainingSessions.AsNoTracking()
                .Include(x => x.Parts).ThenInclude(p => p.Sections)
                .Include(x => x.Microcycle!).ThenInclude(m => m.Macrocycle)
                .AsSplitQuery()
                .FirstOrDefaultAsync(x => x.TrainingSessionId == sessionId &&
                                          x.Microcycle!.Macrocycle!.AthleteId == athleteId, ct);
            if (s is null) return null;

            var elapsed = s.StartTime is null ? 0
                : IsDone(s.Status) && s.EndTime.HasValue ? (int)(s.EndTime.Value - s.StartTime.Value).TotalSeconds
                : (int)(DateTime.Now - s.StartTime.Value).TotalSeconds;

            return new TrainingPlayerDto
            {
                TrainingSessionId = s.TrainingSessionId,
                Date = s.Microcycle!.StartDate.Date.AddDays(DayOffset(s.DayOfWeek)),
                DayOfWeek = s.DayOfWeek,
                MacrocycleName = s.Microcycle.Macrocycle?.Name ?? string.Empty,
                MicrocycleNumber = s.Microcycle.Number,
                MicrocycleType = s.Microcycle.Type,
                Status = s.Status,
                PlannedDuration = s.Duration,
                ElapsedSeconds = Math.Max(0, elapsed),
                TotalThrows = s.Parts.SelectMany(p => p.Sections).Sum(x => x.NumberOfThrows),
                Parts = s.Parts.OrderBy(p => p.Order).Select(p => new TrainingPlayerPartDto
                {
                    SessionPartId = p.SessionPartId,
                    Name = p.Name,
                    Order = p.Order,
                    Sections = p.Sections
                        .OrderBy(x => x.CreatedAt)
                        .ThenBy(x => x.Name)
                        .Select(Section)
                        .ToList(),
                }).ToList(),
            };
        }

        private static TrainingPlayerSectionDto Section(Models.Entities.SessionSection x) => new()
        {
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
            Status = Norm(x.Status) is Done or Skipped ? Norm(x.Status) : Pending,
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
