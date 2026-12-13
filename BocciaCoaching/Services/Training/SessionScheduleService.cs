using System.Text.RegularExpressions;
using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Notifications;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Training
{
    // ── DTO ──

    /// <summary>ES: Datos para copiar o mover una sesión: su fecha, su atleta y a quién se puede copiar.</summary>
    public sealed class SessionScheduleOptionsDto
    {
        public Guid TrainingSessionId { get; set; }
        public DateTime Date { get; set; }
        public string? ScheduledTime { get; set; }
        public Guid AthleteId { get; set; }
        public string AthleteName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;

        /// <summary>ES: Se puede mover (aún no se inicia).</summary>
        public bool CanMove { get; set; }

        /// <summary>ES: Primer día al que se puede llevar (hoy).</summary>
        public DateTime Today { get; set; }

        /// <summary>ES: Atletas del equipo con semanas planificadas desde hoy (el de la sesión primero).</summary>
        public List<SessionScheduleAthleteDto> Athletes { get; set; } = new();
    }

    public sealed class SessionScheduleAthleteDto
    {
        public Guid AthleteId { get; set; }
        public string Name { get; set; } = string.Empty;

        /// <summary>ES: Rango de fechas con semanas planificadas (desde hoy).</summary>
        public DateTime From { get; set; }
        public DateTime To { get; set; }
    }

    public sealed class CopySessionDto
    {
        public DateTime Date { get; set; }

        /// <summary>ES: Hora "HH:mm". Null = la misma de la sesión original.</summary>
        public string? ScheduledTime { get; set; }

        /// <summary>ES: Atletas que reciben la copia. Vacío o null = el mismo atleta.</summary>
        public List<Guid>? AthleteIds { get; set; }
    }

    public sealed class MoveSessionDto
    {
        public DateTime Date { get; set; }

        /// <summary>ES: Hora "HH:mm". Null = se conserva.</summary>
        public string? ScheduledTime { get; set; }
    }

    public sealed class SessionPlacementDto
    {
        public Guid TrainingSessionId { get; set; }
        public Guid MicrocycleId { get; set; }
        public Guid AthleteId { get; set; }
        public string AthleteName { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        public string DayOfWeek { get; set; } = string.Empty;
    }

    public sealed class SessionCopyResultDto
    {
        public List<SessionPlacementDto> Created { get; set; } = new();

        /// <summary>ES: Atletas a los que no se pudo copiar y por qué.</summary>
        public List<string> Skipped { get; set; } = new();
    }

    public interface ISessionScheduleService
    {
        Task<ResponseContract<SessionScheduleOptionsDto>> OptionsAsync(Guid sessionId, DateTime today,
            Func<Guid, Task<bool>> canManageMicrocycle, CancellationToken ct = default);

        Task<ResponseContract<SessionCopyResultDto>> CopyAsync(Guid sessionId, CopySessionDto dto, Guid actorId, DateTime today,
            Func<Guid, Task<bool>> canManageMicrocycle, CancellationToken ct = default);

        Task<ResponseContract<SessionPlacementDto>> MoveAsync(Guid sessionId, MoveSessionDto dto, Guid actorId, DateTime today,
            Func<Guid, Task<bool>> canManageMicrocycle, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Copiar una sesión a otra fecha (y a otros atletas del equipo) y moverla de día mientras no se
    /// haya iniciado. La fecha cae en la semana (microciclo) planificada del atleta que la contiene.
    /// </summary>
    public sealed class SessionScheduleService(ApplicationDbContext context, INotifier notifier) : ISessionScheduleService
    {
        public const int MaxAthletesPerCopy = 30;

        private static readonly string[] Days = { "lunes", "martes", "miercoles", "jueves", "viernes", "sabado", "domingo" };
        private static readonly Regex TimeFormat = new(@"^([01]\d|2[0-3]):[0-5]\d$", RegexOptions.Compiled);

        /// <summary>ES: Nombre del día (sin tildes, como se guarda).</summary>
        public static string DayName(DateTime date) => Days[((int)date.DayOfWeek + 6) % 7];

        public static int DayOffset(string? day)
        {
            var i = Array.IndexOf(Days, (day ?? string.Empty).Trim().ToLowerInvariant()
                .Replace("é", "e").Replace("á", "a"));
            return i < 0 ? 0 : i;
        }

        /// <summary>ES: Fecha real de la sesión: inicio de su semana más el día.</summary>
        public static DateTime SessionDate(DateTime microcycleStart, string? day) => microcycleStart.Date.AddDays(DayOffset(day));

        /// <summary>ES: Aún no se inicia: programada, sin hora de inicio y sin tandas empezadas.</summary>
        public static bool NotStarted(TrainingSession s) =>
            string.Equals((s.Status ?? string.Empty).Trim(), "programada", StringComparison.OrdinalIgnoreCase) &&
            s.StartTime == null &&
            s.Parts.All(p => p.Sections.All(x => x.StartTime == null &&
                string.Equals((x.Status ?? "pendiente").Trim(), "pendiente", StringComparison.OrdinalIgnoreCase)));

        private sealed record Week(Guid MicrocycleId, Guid MacrocycleId, DateTime StartDate, DateTime EndDate);

        /// <summary>
        /// ES: Semana del atleta que contiene la fecha, en sus macrociclos activos. Se prefiere la del
        /// macrociclo indicado y aquella en la que inicio + día da exactamente la fecha.
        /// </summary>
        private async Task<Week?> WeekForAsync(Guid athleteId, DateTime date, Guid? preferMacro, CancellationToken ct)
        {
            var d = date.Date;
            var weeks = await context.Microcycles.AsNoTracking()
                .Where(m => m.Macrocycle!.AthleteId == athleteId && m.Macrocycle.ArchivedAt == null &&
                            m.StartDate <= d.AddDays(1) && m.EndDate >= d)
                .Select(m => new Week(m.MicrocycleId, m.MacrocycleId, m.StartDate, m.EndDate))
                .ToListAsync(ct);
            var day = DayName(d);
            return weeks
                .Where(w => w.StartDate.Date <= d && w.EndDate.Date >= d && SessionDate(w.StartDate, day) == d)
                .OrderByDescending(w => w.MacrocycleId == preferMacro)
                .ThenByDescending(w => w.StartDate)
                .FirstOrDefault();
        }

        private async Task<int> NextSequenceAsync(Guid microcycleId, string day, CancellationToken ct)
        {
            var max = await context.TrainingSessions.AsNoTracking()
                .Where(s => s.MicrocycleId == microcycleId && s.DayOfWeek == day)
                .Select(s => s.Sequence ?? 0)
                .ToListAsync(ct);
            return max.Count == 0 ? 1 : max.Max() + 1;
        }

        private static string? ValidateTime(string? time) =>
            time == null || TimeFormat.IsMatch(time.Trim()) ? null : "La hora debe tener el formato HH:mm.";

        public async Task<ResponseContract<SessionScheduleOptionsDto>> OptionsAsync(Guid sessionId, DateTime today,
            Func<Guid, Task<bool>> canManageMicrocycle, CancellationToken ct = default)
        {
            var s = await context.TrainingSessions.AsNoTracking()
                .Include(x => x.Parts).ThenInclude(p => p.Sections)
                .Include(x => x.Microcycle!).ThenInclude(m => m.Macrocycle)
                .FirstOrDefaultAsync(x => x.TrainingSessionId == sessionId, ct);
            if (s?.Microcycle?.Macrocycle == null) return ResponseContract<SessionScheduleOptionsDto>.NotFound("La sesión no existe.");
            var macro = s.Microcycle.Macrocycle;
            var from = today.Date;

            // Atletas del equipo con semanas desde hoy en macrociclos activos.
            var rows = await context.Microcycles.AsNoTracking()
                .Where(m => m.Macrocycle!.TeamId == macro.TeamId && m.Macrocycle.ArchivedAt == null && m.EndDate >= from)
                .Select(m => new { m.Macrocycle!.AthleteId, m.MicrocycleId, m.StartDate, m.EndDate })
                .ToListAsync(ct);
            var ranges = rows
                .GroupBy(m => m.AthleteId)
                .Select(g => new
                {
                    AthleteId = g.Key,
                    From = g.Min(m => m.StartDate),
                    To = g.Max(m => m.EndDate),
                    AnyMicro = g.First().MicrocycleId,
                })
                .ToList();
            var ids = ranges.Select(r => r.AthleteId).Append(macro.AthleteId).Distinct().ToList();
            var names = await context.Users.AsNoTracking()
                .Where(u => ids.Contains(u.UserId))
                .Select(u => new { u.UserId, Name = (u.FirstName + " " + u.LastName).Trim() })
                .ToDictionaryAsync(u => u.UserId, u => u.Name, ct);

            var athletes = new List<SessionScheduleAthleteDto>();
            foreach (var r in ranges)
            {
                if (r.AthleteId != macro.AthleteId && !await canManageMicrocycle(r.AnyMicro)) continue;
                athletes.Add(new SessionScheduleAthleteDto
                {
                    AthleteId = r.AthleteId,
                    Name = names.TryGetValue(r.AthleteId, out var n) && n.Length > 0 ? n : "Atleta",
                    From = r.From.Date < from ? from : r.From.Date,
                    To = r.To.Date,
                });
            }
            athletes = athletes
                .OrderByDescending(a => a.AthleteId == macro.AthleteId)
                .ThenBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            return ResponseContract<SessionScheduleOptionsDto>.Ok(new SessionScheduleOptionsDto
            {
                TrainingSessionId = s.TrainingSessionId,
                Date = SessionDate(s.Microcycle.StartDate, s.DayOfWeek),
                ScheduledTime = s.ScheduledTime,
                AthleteId = macro.AthleteId,
                AthleteName = names.TryGetValue(macro.AthleteId, out var an) && an.Length > 0 ? an : macro.AthleteName,
                Status = s.Status,
                CanMove = NotStarted(s),
                Today = from,
                Athletes = athletes,
            });
        }

        public async Task<ResponseContract<SessionCopyResultDto>> CopyAsync(Guid sessionId, CopySessionDto dto, Guid actorId,
            DateTime today, Func<Guid, Task<bool>> canManageMicrocycle, CancellationToken ct = default)
        {
            var date = dto.Date.Date;
            if (date < today.Date) return ResponseContract<SessionCopyResultDto>.Invalid("Elige hoy o una fecha futura.");
            var timeError = ValidateTime(dto.ScheduledTime);
            if (timeError != null) return ResponseContract<SessionCopyResultDto>.Invalid(timeError);

            var source = await context.TrainingSessions.AsNoTracking()
                .Include(x => x.Parts).ThenInclude(p => p.Sections)
                .Include(x => x.Microcycle!).ThenInclude(m => m.Macrocycle)
                .FirstOrDefaultAsync(x => x.TrainingSessionId == sessionId, ct);
            if (source?.Microcycle?.Macrocycle == null) return ResponseContract<SessionCopyResultDto>.NotFound("La sesión no existe.");
            var macro = source.Microcycle.Macrocycle;

            var targets = (dto.AthleteIds is { Count: > 0 } list ? list : new List<Guid> { macro.AthleteId }).Distinct().ToList();
            if (targets.Count > MaxAthletesPerCopy)
                return ResponseContract<SessionCopyResultDto>.Invalid($"Puedes copiar a máximo {MaxAthletesPerCopy} atletas a la vez.");

            var names = await context.Users.AsNoTracking()
                .Where(u => targets.Contains(u.UserId))
                .Select(u => new { u.UserId, Name = (u.FirstName + " " + u.LastName).Trim() })
                .ToDictionaryAsync(u => u.UserId, u => u.Name, ct);

            var day = DayName(date);
            var result = new SessionCopyResultDto();
            var created = new List<(TrainingSession Session, Guid AthleteId)>();
            foreach (var athleteId in targets)
            {
                var name = names.TryGetValue(athleteId, out var n) && n.Length > 0 ? n : "Atleta";
                var week = await WeekForAsync(athleteId, date, athleteId == macro.AthleteId ? macro.MacrocycleId : null, ct);
                if (week == null)
                {
                    result.Skipped.Add($"{name}: no tiene una semana planificada para el {date:dd/MM/yyyy}.");
                    continue;
                }
                if (!await canManageMicrocycle(week.MicrocycleId))
                {
                    result.Skipped.Add($"{name}: no puedes programar sesiones en su plan.");
                    continue;
                }
                var copy = Clone(source, week.MicrocycleId, day, dto.ScheduledTime?.Trim() ?? source.ScheduledTime,
                    await NextSequenceAsync(week.MicrocycleId, day, ct));
                context.TrainingSessions.Add(copy);
                created.Add((copy, athleteId));
                result.Created.Add(new SessionPlacementDto
                {
                    TrainingSessionId = copy.TrainingSessionId,
                    MicrocycleId = week.MicrocycleId,
                    AthleteId = athleteId,
                    AthleteName = name,
                    Date = date,
                    DayOfWeek = day,
                });
            }

            if (created.Count == 0)
                return ResponseContract<SessionCopyResultDto>.Invalid(result.Skipped.FirstOrDefault() ?? "No se pudo copiar la sesión.");

            await context.SaveChangesAsync(ct);
            foreach (var micro in created.Select(c => c.Session.MicrocycleId).Distinct())
            {
                try { await notifier.SessionsPlannedAsync(micro, actorId, created.Count(c => c.Session.MicrocycleId == micro), ct); }
                catch { /* la copia ya quedó guardada */ }
            }
            return ResponseContract<SessionCopyResultDto>.Ok(result,
                created.Count == 1 ? "Sesión copiada." : $"Sesión copiada a {created.Count} atletas.");
        }

        public async Task<ResponseContract<SessionPlacementDto>> MoveAsync(Guid sessionId, MoveSessionDto dto, Guid actorId,
            DateTime today, Func<Guid, Task<bool>> canManageMicrocycle, CancellationToken ct = default)
        {
            var date = dto.Date.Date;
            if (date < today.Date) return ResponseContract<SessionPlacementDto>.Invalid("Elige hoy o una fecha futura.");
            var timeError = ValidateTime(dto.ScheduledTime);
            if (timeError != null) return ResponseContract<SessionPlacementDto>.Invalid(timeError);

            var s = await context.TrainingSessions
                .Include(x => x.Parts).ThenInclude(p => p.Sections)
                .Include(x => x.Microcycle!).ThenInclude(m => m.Macrocycle)
                .FirstOrDefaultAsync(x => x.TrainingSessionId == sessionId, ct);
            if (s?.Microcycle?.Macrocycle == null) return ResponseContract<SessionPlacementDto>.NotFound("La sesión no existe.");
            if (!NotStarted(s))
                return ResponseContract<SessionPlacementDto>.Invalid("Solo se puede mover una sesión que aún no se ha iniciado.");

            var macro = s.Microcycle.Macrocycle;
            var oldDate = SessionDate(s.Microcycle.StartDate, s.DayOfWeek);
            var newTime = dto.ScheduledTime?.Trim();
            if (oldDate == date && (newTime == null || newTime == s.ScheduledTime))
                return ResponseContract<SessionPlacementDto>.Invalid("La sesión ya está programada ese día.");

            var week = await WeekForAsync(macro.AthleteId, date, macro.MacrocycleId, ct);
            if (week == null)
                return ResponseContract<SessionPlacementDto>.Invalid($"El atleta no tiene una semana planificada para el {date:dd/MM/yyyy}.");
            if (week.MicrocycleId != s.MicrocycleId && !await canManageMicrocycle(week.MicrocycleId))
                return ResponseContract<SessionPlacementDto>.Forbidden("No puedes programar sesiones en esa semana.");

            var day = DayName(date);
            if (oldDate != date)
            {
                s.Sequence = await NextSequenceAsync(week.MicrocycleId, day, ct);
                s.MicrocycleId = week.MicrocycleId;
                s.DayOfWeek = day;
            }
            if (newTime != null) s.ScheduledTime = newTime;
            s.UpdatedAt = DateTime.Now;
            await context.SaveChangesAsync(ct);

            if (oldDate != date && macro.AthleteId != actorId)
            {
                try
                {
                    await notifier.NotifyAsync(macro.AthleteId, actorId, NotificationKinds.Training, "Sesión reprogramada",
                        $"Tu entrenador movió la sesión del {oldDate:dd/MM} al {Spanish(day)} {date:dd/MM}" +
                        (s.ScheduledTime != null ? $" a las {s.ScheduledTime}." : "."),
                        s.TrainingSessionId, ct, NotificationTargets.AthleteTraining);
                }
                catch { /* el cambio ya quedó guardado */ }
            }

            return ResponseContract<SessionPlacementDto>.Ok(new SessionPlacementDto
            {
                TrainingSessionId = s.TrainingSessionId,
                MicrocycleId = week.MicrocycleId,
                AthleteId = macro.AthleteId,
                AthleteName = macro.AthleteName,
                Date = date,
                DayOfWeek = day,
            }, "Sesión movida.");
        }

        private static string Spanish(string day) => day switch
        {
            "miercoles" => "miércoles",
            "sabado" => "sábado",
            _ => day,
        };

        /// <summary>
        /// ES: Copia la planificación (bloques, tandas, metas, jugadas y cuestionarios) sin nada de la
        /// ejecución: estado programada, sin tiempos, fotos, RPE, aciertos ni comentarios.
        /// </summary>
        public static TrainingSession Clone(TrainingSession source, Guid microcycleId, string day, string? scheduledTime, int sequence)
        {
            var now = DateTime.Now;
            var copy = new TrainingSession
            {
                TrainingSessionId = Guid.NewGuid(),
                MicrocycleId = microcycleId,
                DayOfWeek = day,
                Duration = source.Duration,
                Status = "programada",
                Sequence = sequence,
                PlannedRpe = source.PlannedRpe,
                ScheduledTime = scheduledTime,
                ThrowPercentage = source.ThrowPercentage,
                TotalThrowsBase = source.TotalThrowsBase,
                CreatedAt = now,
            };
            var groups = new Dictionary<Guid, Guid>();
            foreach (var p in source.Parts.OrderBy(p => p.Order))
            {
                var part = new SessionPart
                {
                    SessionPartId = Guid.NewGuid(),
                    TrainingSessionId = copy.TrainingSessionId,
                    Name = p.Name,
                    Order = p.Order,
                    QuizId = p.QuizId,
                    PlayOrder = p.PlayOrder,
                    CreatedAt = now,
                };
                // Mismo orden que el original (se ordena por fecha de creación y número de serie).
                var index = 0;
                foreach (var x in p.Sections.OrderBy(x => x.CreatedAt).ThenBy(x => x.SetIndex ?? 0))
                {
                    var created = now.AddMilliseconds(index++);
                    Guid? group = null;
                    if (x.SetGroupId is { } g)
                    {
                        if (!groups.TryGetValue(g, out var ng)) groups[g] = ng = Guid.NewGuid();
                        group = ng;
                    }
                    part.Sections.Add(new SessionSection
                    {
                        SessionSectionId = Guid.NewGuid(),
                        SessionPartId = part.SessionPartId,
                        Name = x.Name,
                        NumberOfThrows = x.NumberOfThrows,
                        Status = "pendiente",
                        IsOwnDiagonal = x.IsOwnDiagonal,
                        Modality = x.Modality,
                        Box = x.Box,
                        BallColor = x.BallColor,
                        Distance = x.Distance,
                        RightHandPercent = x.RightHandPercent,
                        Meters = x.Meters,
                        SetGroupId = group,
                        SetIndex = x.SetIndex,
                        SetCount = x.SetCount,
                        SetSize = x.SetSize,
                        JackX = x.JackX,
                        JackY = x.JackY,
                        PlayJson = x.PlayJson,
                        GoalMode = x.GoalMode,
                        MinHits = x.MinHits,
                        TargetHits = x.TargetHits,
                        PlannedThrows = x.PlannedThrows,
                        Observation = x.Observation,
                        CreatedAt = created,
                    });
                }
                copy.Parts.Add(part);
            }
            return copy;
        }
    }
}
