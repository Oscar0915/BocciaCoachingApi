using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.I18n;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Services.Training;
using BocciaCoaching.Services.Wellness;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BocciaCoaching.Services.Reminders
{
    public sealed class ReminderSettingsDto
    {
        public bool SessionReminders { get; set; } = true;
        public bool WellnessReminders { get; set; } = true;
        /// <summary>ES: Hora local (0-23) del recordatorio de bienestar.</summary>
        public int WellnessHour { get; set; } = 7;
    }

    public interface IReminderSettingsService
    {
        Task<ResponseContract<ReminderSettingsDto>> GetAsync(Guid userId, CancellationToken ct = default);
        Task<ResponseContract<ReminderSettingsDto>> SaveAsync(Guid userId, ReminderSettingsDto dto, CancellationToken ct = default);
    }

    public sealed class ReminderSettingsService(ApplicationDbContext context) : IReminderSettingsService
    {
        public async Task<ResponseContract<ReminderSettingsDto>> GetAsync(Guid userId, CancellationToken ct = default)
        {
            var row = await context.UserReminderSettings.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == userId, ct);
            return ResponseContract<ReminderSettingsDto>.Ok(row == null
                ? new ReminderSettingsDto()
                : new ReminderSettingsDto { SessionReminders = row.SessionReminders, WellnessReminders = row.WellnessReminders, WellnessHour = row.WellnessHour });
        }

        public async Task<ResponseContract<ReminderSettingsDto>> SaveAsync(Guid userId, ReminderSettingsDto dto, CancellationToken ct = default)
        {
            if (dto.WellnessHour is < 0 or > 23)
                return ResponseContract<ReminderSettingsDto>.Invalid("La hora debe estar entre 0 y 23.");
            var row = await context.UserReminderSettings.FirstOrDefaultAsync(s => s.UserId == userId, ct);
            if (row == null)
            {
                row = new UserReminderSetting { UserId = userId };
                context.UserReminderSettings.Add(row);
            }
            row.SessionReminders = dto.SessionReminders;
            row.WellnessReminders = dto.WellnessReminders;
            row.WellnessHour = dto.WellnessHour;
            row.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            return await GetAsync(userId, ct);
        }
    }

    /// <summary>
    /// ES: Busca y envía los recordatorios que tocan ahora. Lo llama el
    /// <see cref="ReminderDispatcher"/> cada pocos minutos; también se puede
    /// invocar con una hora fija en las pruebas.
    ///
    /// - Sesión programada con hora: aviso al atleta ~1 hora antes (hora local
    ///   del atleta: columna User.TimeZone, que la app actualiza al registrar
    ///   el dispositivo; sin ella, la zona por defecto de Wellness).
    /// - Bienestar diario: a la hora elegida (7 a. m. por defecto), si el atleta
    ///   tiene equipo y aún no respondió el de hoy.
    /// Cada aviso queda en ReminderLog para no repetirse.
    /// </summary>
    public sealed class ReminderScanService(ApplicationDbContext context, INotifier notifier, IOptions<WellnessOptions> wellness)
    {
        /// <summary>ES: Ventana del aviso de sesión: entre 50 y 70 minutos antes.</summary>
        private const int SessionWindowFromMinutes = 50;
        private const int SessionWindowToMinutes = 70;

        /// <summary>ES: El de bienestar se intenta durante los 20 minutos después de la hora elegida.</summary>
        private const int WellnessWindowMinutes = 20;

        public async Task<int> RunOnceAsync(DateTime utcNow, CancellationToken ct = default)
        {
            var sent = 0;
            sent += await SessionRemindersAsync(utcNow, ct);
            sent += await WellnessRemindersAsync(utcNow, ct);
            return sent;
        }

        private TimeZoneInfo ZoneOf(string? timeZone)
        {
            foreach (var id in new[] { timeZone, wellness.Value.DefaultTimeZone })
            {
                if (string.IsNullOrWhiteSpace(id)) continue;
                try
                {
                    return TimeZoneInfo.FindSystemTimeZoneById(id!);
                }
                catch (TimeZoneNotFoundException) { }
                catch (InvalidTimeZoneException) { }
            }
            return TimeZoneInfo.Utc;
        }

        private async Task<int> SessionRemindersAsync(DateTime utcNow, CancellationToken ct)
        {
            // Sesiones programadas con hora en microciclos vigentes (±2 días por zonas horarias).
            var from = utcNow.Date.AddDays(-2);
            var to = utcNow.Date.AddDays(2);
            var rows = await context.TrainingSessions.AsNoTracking()
                .Where(s => s.Status == "programada" && s.ScheduledTime != null && s.ScheduledTime != "" &&
                            s.Microcycle!.StartDate <= to && s.Microcycle.EndDate >= from &&
                            s.Microcycle.Macrocycle!.ArchivedAt == null)
                .Select(s => new
                {
                    s.TrainingSessionId,
                    s.DayOfWeek,
                    s.ScheduledTime,
                    s.Microcycle!.StartDate,
                    AthleteId = s.Microcycle.Macrocycle!.AthleteId,
                })
                .ToListAsync(ct);
            if (rows.Count == 0) return 0;

            var athleteIds = rows.Select(r => r.AthleteId).Distinct().ToList();
            var zones = await context.Users.AsNoTracking().Where(u => athleteIds.Contains(u.UserId))
                .Select(u => new { u.UserId, u.TimeZone, u.Language })
                .ToDictionaryAsync(u => u.UserId, u => new { u.TimeZone, u.Language }, ct);
            var muted = (await context.UserReminderSettings.AsNoTracking()
                    .Where(s => athleteIds.Contains(s.UserId) && !s.SessionReminders)
                    .Select(s => s.UserId).ToListAsync(ct))
                .ToHashSet();

            var sent = 0;
            foreach (var r in rows)
            {
                if (muted.Contains(r.AthleteId)) continue;
                if (!TimeSpan.TryParse(r.ScheduledTime, out var time)) continue;
                var info = zones.TryGetValue(r.AthleteId, out var z) ? z : null;
                var zone = ZoneOf(info?.TimeZone);
                var localNow = TimeZoneInfo.ConvertTime(utcNow, zone);
                var scheduled = SessionScheduleService.SessionDate(r.StartDate, r.DayOfWeek).Add(time);
                var minutesUntil = (scheduled - localNow).TotalMinutes;
                if (minutesUntil <= SessionWindowFromMinutes || minutesUntil > SessionWindowToMinutes) continue;

                var refKey = r.TrainingSessionId.ToString();
                if (await context.ReminderLogs.AsNoTracking().AnyAsync(l => l.UserId == r.AthleteId && l.Kind == "session" && l.RefKey == refKey, ct))
                    continue;
                context.ReminderLogs.Add(new ReminderLog { UserId = r.AthleteId, Kind = "session", RefKey = refKey });
                await context.SaveChangesAsync(ct);
                var lang = ServerTexts.Normalize(info?.Language);
                await notifier.NotifyAsync(r.AthleteId, r.AthleteId, NotificationKinds.Training,
                    ServerTexts.SessionReminderTitle(lang, scheduled),
                    ServerTexts.SessionReminderBody(lang),
                    r.TrainingSessionId, ct, NotificationTargets.TrainingSession(r.TrainingSessionId));
                sent++;
            }
            return sent;
        }

        private async Task<int> WellnessRemindersAsync(DateTime utcNow, CancellationToken ct)
        {
            // Atletas activos con equipo (el bienestar diario es parte del seguimiento del equipo).
            var athletes = await context.Users.AsNoTracking()
                .Where(u => u.Status != false &&
                            u.UserRoles!.Any(r => r.RolId == RoleIds.Athlete) &&
                            context.TeamsUsers.Any(tu => tu.UserId == u.UserId && tu.Status))
                .Select(u => new { u.UserId, u.TimeZone, u.Language })
                .ToListAsync(ct);
            if (athletes.Count == 0) return 0;

            var ids = athletes.Select(a => a.UserId).ToList();
            var settings = await context.UserReminderSettings.AsNoTracking()
                .Where(s => ids.Contains(s.UserId))
                .ToDictionaryAsync(s => s.UserId, ct);

            var sent = 0;
            foreach (var a in athletes)
            {
                var setting = settings.TryGetValue(a.UserId, out var s) ? s : null;
                if (setting is { WellnessReminders: false }) continue;
                var hour = setting?.WellnessHour ?? 7;
                var zone = ZoneOf(a.TimeZone);
                var localNow = TimeZoneInfo.ConvertTime(utcNow, zone);
                var start = localNow.Date.AddHours(hour);
                if (localNow < start || localNow >= start.AddMinutes(WellnessWindowMinutes)) continue;

                var day = localNow.Date;
                if (await context.DailyWellnessAssessments.AsNoTracking().AnyAsync(w => w.AthleteId == a.UserId && w.AssessmentDate == day, ct))
                    continue;
                var refKey = day.ToString("yyyy-MM-dd");
                if (await context.ReminderLogs.AsNoTracking().AnyAsync(l => l.UserId == a.UserId && l.Kind == "wellness" && l.RefKey == refKey, ct))
                    continue;
                context.ReminderLogs.Add(new ReminderLog { UserId = a.UserId, Kind = "wellness", RefKey = refKey });
                await context.SaveChangesAsync(ct);
                var lang = ServerTexts.Normalize(a.Language);
                await notifier.NotifyAsync(a.UserId, a.UserId, NotificationKinds.General,
                    ServerTexts.WellnessReminderTitle(lang),
                    ServerTexts.WellnessReminderBody(lang),
                    null, ct, "wellness");
                sent++;
            }
            return sent;
        }
    }

    /// <summary>ES: Corre el escaneo de recordatorios cada 5 minutos.</summary>
    public sealed class ReminderDispatcher(IServiceScopeFactory scopes, ILogger<ReminderDispatcher> logger) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Pequeña espera para no competir con el mantenimiento del arranque.
            try
            {
                await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    var scan = scope.ServiceProvider.GetRequiredService<ReminderScanService>();
                    var sent = await scan.RunOnceAsync(DateTime.UtcNow, stoppingToken);
                    if (sent > 0) logger.LogInformation("Recordatorios enviados: {Count}", sent);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (Exception e)
                {
                    logger.LogError(e, "Fallo al enviar recordatorios");
                }
                try
                {
                    await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }
    }
}
