using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;
using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: Días y franjas en que el atleta puede entrenar. Es una guía para el entrenador al
    /// programar sesiones (no las bloquea). Un día puede tener varias sesiones: el atleta indica
    /// cuántas como máximo y en qué franjas (mañana, tarde, noche).
    /// </summary>
    [Table("AthleteAvailability")]
    public class AthleteAvailability
    {
        [Key]
        public Guid AthleteId { get; set; }

        /// <summary>ES: JSON con los 7 días (<see cref="BocciaCoaching.Services.Training.AvailabilityDayDto"/>).</summary>
        public string DaysJson { get; set; } = "[]";

        [MaxLength(300)]
        public string? Notes { get; set; }

        public DateTime UpdatedAt { get; set; }
    }
}

namespace BocciaCoaching.Services.Training
{
    /// <summary>ES: Disponibilidad de un día (1 = lunes … 7 = domingo).</summary>
    public sealed class AvailabilityDayDto
    {
        public int DayOfWeek { get; set; }
        public bool Available { get; set; }
        public bool Morning { get; set; }
        public bool Afternoon { get; set; }
        public bool Evening { get; set; }
        /// <summary>ES: Máximo de sesiones que puede hacer ese día (1 a 4).</summary>
        public int MaxSessions { get; set; } = 1;
    }

    public sealed class AthleteAvailabilityDto
    {
        public Guid AthleteId { get; set; }
        /// <summary>ES: false si el atleta aún no la ha definido (se devuelven los 7 días disponibles).</summary>
        public bool IsSet { get; set; }
        public List<AvailabilityDayDto> Days { get; set; } = new();
        public string? Notes { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public sealed class SaveAvailabilityDto
    {
        public List<AvailabilityDayDto> Days { get; set; } = new();
        [MaxLength(300)]
        public string? Notes { get; set; }
    }

    /// <summary>ES: Sesión ya programada en la semana (para avisar si el día ya está lleno).</summary>
    public sealed class WeekSessionSlotDto
    {
        public Guid TrainingSessionId { get; set; }
        public int DayOfWeek { get; set; }
        /// <summary>ES: Hora de inicio "HH:mm" si se conoce.</summary>
        public string? Time { get; set; }
    }

    /// <summary>ES: Lo que necesita el formulario de sesión para advertir al entrenador.</summary>
    public sealed class MicrocycleAvailabilityDto
    {
        public Guid MicrocycleId { get; set; }
        public Guid AthleteId { get; set; }
        public string AthleteName { get; set; } = string.Empty;
        public DateTime WeekStart { get; set; }
        public AthleteAvailabilityDto Availability { get; set; } = new();
        public List<WeekSessionSlotDto> Sessions { get; set; } = new();
    }

    public interface IAthleteAvailabilityService
    {
        Task<ResponseContract<AthleteAvailabilityDto>> GetAsync(Guid athleteId, CancellationToken ct = default);
        Task<ResponseContract<AthleteAvailabilityDto>> SaveAsync(Guid athleteId, SaveAvailabilityDto dto, CancellationToken ct = default);
        Task<ResponseContract<AthleteAvailabilityDto>> GetForCoachAsync(Guid coachId, Guid athleteId, CancellationToken ct = default);
        Task<ResponseContract<MicrocycleAvailabilityDto>> ForMicrocycleAsync(Guid coachId, Guid microcycleId, Guid? excludeSessionId, CancellationToken ct = default);
        /// <summary>ES: Disponibilidad de varios atletas a la vez (agenda del entrenador).</summary>
        Task<Dictionary<Guid, AthleteAvailabilityDto>> ManyAsync(IEnumerable<Guid> athleteIds, CancellationToken ct = default);
    }

    public sealed class AthleteAvailabilityService(
        ApplicationDbContext context,
        INotifier notifier,
        ILogger<AthleteAvailabilityService> logger) : IAthleteAvailabilityService
    {
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        public async Task<ResponseContract<AthleteAvailabilityDto>> GetAsync(Guid athleteId, CancellationToken ct = default)
        {
            var row = await context.AthleteAvailabilities.AsNoTracking().FirstOrDefaultAsync(a => a.AthleteId == athleteId, ct);
            return ResponseContract<AthleteAvailabilityDto>.Ok(ToDto(athleteId, row));
        }

        public async Task<ResponseContract<AthleteAvailabilityDto>> SaveAsync(Guid athleteId, SaveAvailabilityDto dto, CancellationToken ct = default)
        {
            var days = Normalize(dto.Days);
            if (!days.Any(d => d.Available))
                return ResponseContract<AthleteAvailabilityDto>.Invalid("Marca al menos un día en el que puedas entrenar.");
            var json = JsonSerializer.Serialize(days, Json);
            var notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim()[..Math.Min(dto.Notes.Trim().Length, 300)];
            var now = DateTime.UtcNow;

            // INSERT o ExecuteUpdate: no depende del conteo de filas afectadas (MySQL de Hostinger).
            var updated = await context.AthleteAvailabilities.Where(a => a.AthleteId == athleteId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(a => a.DaysJson, json)
                    .SetProperty(a => a.Notes, notes)
                    .SetProperty(a => a.UpdatedAt, now), ct);
            if (updated == 0)
            {
                context.AthleteAvailabilities.Add(new AthleteAvailability { AthleteId = athleteId, DaysJson = json, Notes = notes, UpdatedAt = now });
                await context.SaveChangesAsync(ct);
            }

            await NotifyCoachesAsync(athleteId, days, ct);
            var row = new AthleteAvailability { AthleteId = athleteId, DaysJson = json, Notes = notes, UpdatedAt = now };
            return ResponseContract<AthleteAvailabilityDto>.Ok(ToDto(athleteId, row), "Disponibilidad guardada. Tu entrenador la verá al planificar.");
        }

        public async Task<ResponseContract<AthleteAvailabilityDto>> GetForCoachAsync(Guid coachId, Guid athleteId, CancellationToken ct = default)
        {
            if (!await IsCoachOfAsync(coachId, athleteId, ct))
                return ResponseContract<AthleteAvailabilityDto>.NotFound("El atleta no existe o no es de tus equipos.");
            return await GetAsync(athleteId, ct);
        }

        public async Task<ResponseContract<MicrocycleAvailabilityDto>> ForMicrocycleAsync(
            Guid coachId, Guid microcycleId, Guid? excludeSessionId, CancellationToken ct = default)
        {
            var micro = await context.Microcycles.AsNoTracking()
                .Where(m => m.MicrocycleId == microcycleId)
                .Select(m => new
                {
                    m.MicrocycleId,
                    m.StartDate,
                    m.Macrocycle!.AthleteId,
                    m.Macrocycle.CoachId,
                    First = m.Macrocycle.Athlete!.FirstName,
                    Last = m.Macrocycle.Athlete.LastName,
                    m.Macrocycle.AthleteName,
                })
                .FirstOrDefaultAsync(ct);
            if (micro is null || (micro.CoachId != coachId && !await IsCoachOfAsync(coachId, micro.AthleteId, ct)))
                return ResponseContract<MicrocycleAvailabilityDto>.NotFound("La semana no existe o no es de tus atletas.");

            var sessions = await context.TrainingSessions.AsNoTracking()
                .Where(s => s.MicrocycleId == microcycleId && (excludeSessionId == null || s.TrainingSessionId != excludeSessionId))
                .Select(s => new { s.TrainingSessionId, s.DayOfWeek, s.StartTime, s.ScheduledTime })
                .ToListAsync(ct);

            var availability = (await GetAsync(micro.AthleteId, ct)).Data!;
            var name = $"{micro.First} {micro.Last}".Trim();
            return ResponseContract<MicrocycleAvailabilityDto>.Ok(new MicrocycleAvailabilityDto
            {
                MicrocycleId = micro.MicrocycleId,
                AthleteId = micro.AthleteId,
                AthleteName = name.Length > 0 ? name : string.IsNullOrWhiteSpace(micro.AthleteName) ? "Atleta" : micro.AthleteName,
                WeekStart = micro.StartDate.Date,
                Availability = availability,
                Sessions = sessions.Select(s => new WeekSessionSlotDto
                {
                    TrainingSessionId = s.TrainingSessionId,
                    DayOfWeek = DayNumber(s.DayOfWeek),
                    Time = s.ScheduledTime ?? s.StartTime?.ToString("HH:mm"),
                }).ToList(),
            });
        }

        public async Task<Dictionary<Guid, AthleteAvailabilityDto>> ManyAsync(IEnumerable<Guid> athleteIds, CancellationToken ct = default)
        {
            var ids = athleteIds.Distinct().ToList();
            if (ids.Count == 0) return new();
            var rows = await context.AthleteAvailabilities.AsNoTracking()
                .Where(a => ids.Contains(a.AthleteId))
                .ToListAsync(ct);
            return rows.ToDictionary(r => r.AthleteId, r => ToDto(r.AthleteId, r));
        }

        // ── Utilidades ─────────────────────────────────────────────────

        /// <summary>ES: Lunes = 1 … domingo = 7 a partir del nombre que usa TrainingSession.DayOfWeek.</summary>
        public static int DayNumber(string? day) => (day ?? "").Trim().ToLowerInvariant() switch
        {
            "lunes" => 1,
            "martes" => 2,
            "miercoles" or "miércoles" => 3,
            "jueves" => 4,
            "viernes" => 5,
            "sabado" or "sábado" => 6,
            "domingo" => 7,
            _ => 0,
        };

        private static AthleteAvailabilityDto ToDto(Guid athleteId, AthleteAvailability? row)
        {
            List<AvailabilityDayDto>? days = null;
            if (row is not null)
            {
                try { days = JsonSerializer.Deserialize<List<AvailabilityDayDto>>(row.DaysJson, Json); }
                catch (JsonException) { days = null; }
            }
            return new AthleteAvailabilityDto
            {
                AthleteId = athleteId,
                IsSet = row is not null,
                Days = Normalize(days),
                Notes = row?.Notes,
                UpdatedAt = row is null ? null : DateTime.SpecifyKind(row.UpdatedAt, DateTimeKind.Utc),
            };
        }

        /// <summary>ES: Siempre 7 días ordenados; sin datos = disponible todo el día, 1 sesión.</summary>
        private static List<AvailabilityDayDto> Normalize(IEnumerable<AvailabilityDayDto>? input)
        {
            var byDay = (input ?? Enumerable.Empty<AvailabilityDayDto>())
                .Where(d => d.DayOfWeek is >= 1 and <= 7)
                .GroupBy(d => d.DayOfWeek)
                .ToDictionary(g => g.Key, g => g.Last());
            var list = new List<AvailabilityDayDto>();
            for (var day = 1; day <= 7; day++)
            {
                if (byDay.TryGetValue(day, out var d))
                {
                    var anySlot = d.Morning || d.Afternoon || d.Evening;
                    list.Add(new AvailabilityDayDto
                    {
                        DayOfWeek = day,
                        Available = d.Available,
                        // Disponible sin franjas marcadas = cualquier hora.
                        Morning = d.Available && (d.Morning || !anySlot),
                        Afternoon = d.Available && (d.Afternoon || !anySlot),
                        Evening = d.Available && (d.Evening || !anySlot),
                        MaxSessions = d.Available ? Math.Clamp(d.MaxSessions, 1, 4) : 0,
                    });
                }
                else
                {
                    list.Add(new AvailabilityDayDto
                    {
                        DayOfWeek = day, Available = input is null, Morning = input is null, Afternoon = input is null,
                        Evening = input is null, MaxSessions = input is null ? 1 : 0,
                    });
                }
            }
            return list;
        }

        /// <summary>ES: Es su atleta si le creó un macrociclo o si entrena un equipo donde está el atleta.</summary>
        private async Task<bool> IsCoachOfAsync(Guid coachId, Guid athleteId, CancellationToken ct) =>
            await context.Macrocycles.AsNoTracking().AnyAsync(m => m.CoachId == coachId && m.AthleteId == athleteId, ct) ||
            await context.TeamsUsers.AsNoTracking().AnyAsync(tu => tu.UserId == athleteId && tu.Status &&
                context.Teams.Any(t => t.TeamId == tu.TeamId &&
                    (t.CoachId == coachId ||
                     context.TeamsUsers.Any(c => c.TeamId == t.TeamId && c.UserId == coachId && c.Status))), ct);

        /// <summary>ES: Avisa a los entrenadores del atleta que cambió sus días de entrenamiento.</summary>
        private async Task NotifyCoachesAsync(Guid athleteId, List<AvailabilityDayDto> days, CancellationToken ct)
        {
            try
            {
                var coachIds = await context.TeamsUsers.AsNoTracking()
                    .Where(tu => tu.UserId == athleteId && tu.Status)
                    .Select(tu => tu.Team!.CoachId)
                    .Distinct()
                    .ToListAsync(ct);
                if (coachIds.Count == 0) return;
                var name = await Notifier.NameAsync(context, athleteId, ct) ?? "Un atleta";
                var available = days.Where(d => d.Available).Select(d => d.DayOfWeek).OrderBy(d => d).ToList();
                var receivers = coachIds.Where(c => c != athleteId).ToList();
                // Cada entrenador recibe el aviso en su idioma; al tocarlo abre los días del atleta.
                var languages = await context.Users.AsNoTracking()
                    .Where(u => receivers.Contains(u.UserId))
                    .Select(u => new { u.UserId, u.Language })
                    .ToDictionaryAsync(u => u.UserId, u => BocciaCoaching.Services.I18n.ServerTexts.Normalize(u.Language), ct);
                foreach (var coachId in receivers)
                {
                    var lang = languages.GetValueOrDefault(coachId, "es");
                    await notifier.NotifyAsync(coachId, athleteId, NotificationKinds.Team,
                        BocciaCoaching.Services.I18n.ServerTexts.AvailabilityTitle(lang, name),
                        BocciaCoaching.Services.I18n.ServerTexts.AvailabilityBody(lang, name, available),
                        athleteId, ct, NotificationTargets.AthleteAvailability(athleteId));
                }
            }
            catch (Exception e)
            {
                logger.LogWarning(e, "No se pudo avisar a los entrenadores la disponibilidad de {AthleteId}", athleteId);
            }
        }
    }
}
