using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>ES: Actividad propia del entrenador en su calendario (reunión, viaje, competencia…).</summary>
    [Table("CoachActivity")]
    public class CoachActivity
    {
        [Key]
        public Guid CoachActivityId { get; set; }
        public Guid CoachId { get; set; }
        public Guid? TeamId { get; set; }

        [MaxLength(150)]
        public string Title { get; set; } = string.Empty;

        /// <summary>ES: reunion | viaje | competencia | administrativo | formacion | personal | otro</summary>
        [MaxLength(30)]
        public string Type { get; set; } = "otro";

        public DateTime StartAt { get; set; }
        public DateTime EndAt { get; set; }
        public bool AllDay { get; set; }

        [MaxLength(200)]
        public string? Location { get; set; }

        [MaxLength(2000)]
        public string? Notes { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}

namespace BocciaCoaching.Models.DTO.Agenda
{
    public sealed class CoachActivityDto
    {
        public Guid? ActivityId { get; set; }
        public Guid? TeamId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Type { get; set; } = "otro";

        /// <summary>ES: Fecha y hora locales del entrenador (sin zona).</summary>
        public DateTime StartAt { get; set; }
        public DateTime EndAt { get; set; }
        public bool AllDay { get; set; }
        public string? Location { get; set; }
        public string? Notes { get; set; }
    }

    /// <summary>ES: Sesión de un atleta en la agenda del entrenador.</summary>
    public sealed class AgendaSessionDto
    {
        public Guid TrainingSessionId { get; set; }
        public Guid MicrocycleId { get; set; }
        public Guid MacrocycleId { get; set; }
        public Guid AthleteId { get; set; }
        public string AthleteName { get; set; } = string.Empty;
        public string MacrocycleName { get; set; } = string.Empty;
        public int MicrocycleNumber { get; set; }
        public string MicrocycleType { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        public string DayOfWeek { get; set; } = string.Empty;
        public string Status { get; set; } = "programada";
        public int Duration { get; set; }
        public int Throws { get; set; }
        public int Parts { get; set; }
        public bool HasTheory { get; set; }
        public DateTime? StartTime { get; set; }
        public DateTime? EndTime { get; set; }
        /// <summary>ES: Hora programada "HH:mm" (opcional; puede haber varias sesiones el mismo día).</summary>
        public string? ScheduledTime { get; set; }
        public DateTime CreatedAt { get; set; }

        /// <summary>ES: Lanzamientos de las tandas ya hechas.</summary>
        public int DoneThrows { get; set; }

        /// <summary>ES: Bloques de la sesión en orden, con sus lanzamientos (para la barra de reparto).</summary>
        public List<AgendaBlockDto> Blocks { get; set; } = new();
    }

    /// <summary>ES: Microciclo de un atleta que cae en el rango (para la vista por atleta).</summary>
    public sealed class AgendaBlockDto
    {
        public string Name { get; set; } = string.Empty;
        public int Throws { get; set; }
        public bool IsTheory { get; set; }
    }

    public sealed class AgendaMicroDto
    {
        public Guid MicrocycleId { get; set; }
        public Guid MacrocycleId { get; set; }
        public Guid AthleteId { get; set; }
        public string AthleteName { get; set; } = string.Empty;
        public string MacrocycleName { get; set; } = string.Empty;
        public int Number { get; set; }
        public string Type { get; set; } = string.Empty;
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        /// <summary>ES: Días (1 = lunes … 7 = domingo) en que el atleta dijo que NO puede entrenar.</summary>
        public List<int> UnavailableDays { get; set; } = new();
        /// <summary>ES: Máximo de sesiones por día que indicó el atleta (índice 0 = lunes). Vacío si no la definió.</summary>
        public List<int> MaxSessionsPerDay { get; set; } = new();
    }

    public sealed class CoachAgendaDto
    {
        public DateTime From { get; set; }
        public DateTime To { get; set; }
        public List<CoachActivityDto> Activities { get; set; } = new();
        public List<AgendaSessionDto> Sessions { get; set; } = new();
        public List<AgendaMicroDto> Microcycles { get; set; } = new();
    }
}

namespace BocciaCoaching.Services.Agenda
{
    using BocciaCoaching.Models.DTO.Agenda;

    /// <summary>
    /// ES: Agenda del entrenador: sus actividades propias y las sesiones que programó a sus
    /// atletas (de los macrociclos que dirige o de los equipos que entrena) en un rango de fechas.
    /// </summary>
    public interface ICoachAgendaService
    {
        Task<ResponseContract<CoachAgendaDto>> AgendaAsync(Guid coachId, DateTime from, DateTime to, Guid? teamId, CancellationToken ct = default);
        Task<ResponseContract<CoachActivityDto>> SaveActivityAsync(Guid coachId, Guid? id, CoachActivityDto dto, CancellationToken ct = default);
        Task<ResponseContract<bool>> DeleteActivityAsync(Guid coachId, Guid id, CancellationToken ct = default);
    }

    public sealed class CoachAgendaService(
        ApplicationDbContext context,
        BocciaCoaching.Services.Training.IAthleteAvailabilityService availability) : ICoachAgendaService
    {
        private static readonly string[] Types = { "reunion", "viaje", "competencia", "administrativo", "formacion", "personal", "otro" };

        public async Task<ResponseContract<CoachAgendaDto>> AgendaAsync(
            Guid coachId, DateTime from, DateTime to, Guid? teamId, CancellationToken ct = default)
        {
            from = from.Date;
            to = to.Date;
            if (to < from) (from, to) = (to, from);
            if ((to - from).TotalDays > 120) return ResponseContract<CoachAgendaDto>.Invalid("El rango máximo es de 120 días.");
            var end = to.AddDays(1);

            // Actividades propias que se cruzan con el rango.
            var activities = await context.CoachActivities.AsNoTracking()
                .Where(a => a.CoachId == coachId && a.StartAt < end && a.EndAt >= from &&
                            (teamId == null || a.TeamId == null || a.TeamId == teamId))
                .OrderBy(a => a.StartAt)
                .ToListAsync(ct);

            // Equipos que entrena (como dueño o como entrenador miembro).
            var coachTeams = await context.Teams.AsNoTracking()
                .Where(t => t.CoachId == coachId ||
                            context.TeamsUsers.Any(c => c.TeamId == t.TeamId && c.UserId == coachId && c.Status &&
                                                        c.User!.UserRoles!.Any(ur => ur.RolId == RoleIds.Coach)))
                .Select(t => t.TeamId)
                .ToListAsync(ct);

            var micros = await context.Microcycles.AsNoTracking()
                .Where(m => m.StartDate < end && m.EndDate >= from &&
                            (m.Macrocycle!.CoachId == coachId || coachTeams.Contains(m.Macrocycle.TeamId)) &&
                            // Atletas que salieron del equipo del macro ya no aparecen en la agenda.
                            context.TeamsUsers.Any(tu => tu.TeamId == m.Macrocycle.TeamId && tu.UserId == m.Macrocycle.AthleteId) &&
                            (teamId == null || m.Macrocycle.TeamId == teamId))
                .Select(m => new
                {
                    m.MicrocycleId,
                    m.MacrocycleId,
                    m.Number,
                    m.Type,
                    m.StartDate,
                    m.EndDate,
                    m.Macrocycle!.AthleteId,
                    MacroName = m.Macrocycle.Name,
                    First = m.Macrocycle.Athlete!.FirstName,
                    Last = m.Macrocycle.Athlete.LastName,
                    AthleteName = m.Macrocycle.AthleteName,
                })
                .ToListAsync(ct);

            var microIds = micros.Select(m => m.MicrocycleId).ToList();
            var sessions = await context.TrainingSessions.AsNoTracking()
                .Where(s => microIds.Contains(s.MicrocycleId))
                .Select(s => new
                {
                    s.TrainingSessionId,
                    s.MicrocycleId,
                    s.DayOfWeek,
                    s.Status,
                    s.Duration,
                    s.StartTime,
                    s.EndTime,
                    s.ScheduledTime,
                    s.CreatedAt,
                    Throws = s.Parts.SelectMany(p => p.Sections).Sum(x => (int?)x.NumberOfThrows) ?? 0,
                    Parts = s.Parts.Count,
                    HasTheory = s.Parts.Any(p => p.QuizId != null),
                })
                .ToListAsync(ct);

            // Bloques y lanzamientos hechos de cada sesión (tablero de la semana).
            var sessionIds = sessions.Select(s => s.TrainingSessionId).ToList();
            var parts = await context.SessionParts.AsNoTracking()
                .Where(p => sessionIds.Contains(p.TrainingSessionId))
                .Select(p => new
                {
                    p.TrainingSessionId,
                    p.Name,
                    p.Order,
                    IsTheory = p.QuizId != null,
                    Throws = p.Sections.Sum(x => (int?)x.NumberOfThrows) ?? 0,
                    Done = p.Sections
                        .Where(x => x.EndTime != null || x.Status == "terminada" || x.Status == "finalizada" || x.Status == "completada")
                        .Sum(x => (int?)x.NumberOfThrows) ?? 0,
                })
                .ToListAsync(ct);
            var partsBySession = parts.GroupBy(p => p.TrainingSessionId).ToDictionary(g => g.Key, g => g.OrderBy(p => p.Order).ToList());

            var microById = micros.ToDictionary(m => m.MicrocycleId);
            var result = new CoachAgendaDto
            {
                From = from,
                To = to,
                Activities = activities.Select(ToDto).ToList(),
                Microcycles = micros.Select(m => new AgendaMicroDto
                {
                    MicrocycleId = m.MicrocycleId,
                    MacrocycleId = m.MacrocycleId,
                    AthleteId = m.AthleteId,
                    AthleteName = Display(m.First, m.Last, m.AthleteName),
                    MacrocycleName = m.MacroName,
                    Number = m.Number,
                    Type = m.Type,
                    StartDate = m.StartDate,
                    EndDate = m.EndDate,
                }).OrderBy(m => m.AthleteName).ThenBy(m => m.StartDate).ToList(),
            };
            // Disponibilidad de los atletas (días en que no pueden entrenar), para marcarlos en la agenda.
            var availabilityByAthlete = await availability.ManyAsync(micros.Select(m => m.AthleteId), ct);
            foreach (var mi in result.Microcycles)
            {
                if (!availabilityByAthlete.TryGetValue(mi.AthleteId, out var a) || !a.IsSet) continue;
                mi.UnavailableDays = a.Days.Where(d => !d.Available).Select(d => d.DayOfWeek).ToList();
                mi.MaxSessionsPerDay = a.Days.OrderBy(d => d.DayOfWeek).Select(d => d.MaxSessions).ToList();
            }

            foreach (var s in sessions)
            {
                var m = microById[s.MicrocycleId];
                var date = m.StartDate.Date.AddDays(DayOffset(s.DayOfWeek));
                if (date < from || date > to) continue;
                var ps = partsBySession.GetValueOrDefault(s.TrainingSessionId);
                result.Sessions.Add(new AgendaSessionDto
                {
                    TrainingSessionId = s.TrainingSessionId,
                    MicrocycleId = s.MicrocycleId,
                    MacrocycleId = m.MacrocycleId,
                    AthleteId = m.AthleteId,
                    AthleteName = Display(m.First, m.Last, m.AthleteName),
                    MacrocycleName = m.MacroName,
                    MicrocycleNumber = m.Number,
                    MicrocycleType = m.Type,
                    Date = date,
                    DayOfWeek = s.DayOfWeek,
                    Status = s.Status,
                    Duration = s.Duration,
                    Throws = s.Throws,
                    Parts = s.Parts,
                    HasTheory = s.HasTheory,
                    StartTime = s.StartTime,
                    EndTime = s.EndTime,
                    ScheduledTime = s.ScheduledTime,
                    CreatedAt = s.CreatedAt,
                    DoneThrows = ps?.Sum(p => p.Done) ?? 0,
                    Blocks = ps?.Select(p => new AgendaBlockDto { Name = p.Name, Throws = p.Throws, IsTheory = p.IsTheory }).ToList()
                             ?? new List<AgendaBlockDto>(),
                });
            }
            result.Sessions = result.Sessions
                .OrderBy(s => s.Date).ThenBy(s => s.AthleteName)
                .ThenBy(s => Utils.SessionTime.SortKey(s.ScheduledTime)).ThenBy(s => s.CreatedAt)
                .ToList();
            return ResponseContract<CoachAgendaDto>.Ok(result);
        }

        public async Task<ResponseContract<CoachActivityDto>> SaveActivityAsync(
            Guid coachId, Guid? id, CoachActivityDto dto, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(dto.Title)) return ResponseContract<CoachActivityDto>.Invalid("Ponle un título a la actividad.");
            var type = (dto.Type ?? "otro").Trim().ToLowerInvariant();
            if (!Types.Contains(type)) type = "otro";
            var start = dto.AllDay ? dto.StartAt.Date : dto.StartAt;
            var endAt = dto.AllDay ? dto.EndAt.Date : dto.EndAt;
            if (endAt < start) return ResponseContract<CoachActivityDto>.Invalid("La actividad no puede terminar antes de empezar.");
            if ((endAt - start).TotalDays > 60) return ResponseContract<CoachActivityDto>.Invalid("Una actividad puede durar máximo 60 días.");

            CoachActivity? a;
            if (id is { } existing)
            {
                a = await context.CoachActivities.FirstOrDefaultAsync(x => x.CoachActivityId == existing && x.CoachId == coachId, ct);
                if (a is null) return ResponseContract<CoachActivityDto>.NotFound("La actividad no existe.");
                a.UpdatedAt = DateTime.UtcNow;
            }
            else
            {
                a = new CoachActivity { CoachActivityId = Guid.NewGuid(), CoachId = coachId, CreatedAt = DateTime.UtcNow };
                context.CoachActivities.Add(a);
            }
            a.TeamId = dto.TeamId;
            a.Title = dto.Title.Trim().Length > 150 ? dto.Title.Trim()[..150] : dto.Title.Trim();
            a.Type = type;
            a.StartAt = start;
            a.EndAt = endAt;
            a.AllDay = dto.AllDay;
            a.Location = string.IsNullOrWhiteSpace(dto.Location) ? null : dto.Location.Trim()[..Math.Min(200, dto.Location.Trim().Length)];
            a.Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim()[..Math.Min(2000, dto.Notes.Trim().Length)];
            await context.SaveChangesAsync(ct);
            return ResponseContract<CoachActivityDto>.Ok(ToDto(a), id == null ? "Actividad creada" : "Actividad actualizada");
        }

        public async Task<ResponseContract<bool>> DeleteActivityAsync(Guid coachId, Guid id, CancellationToken ct = default)
        {
            var a = await context.CoachActivities.FirstOrDefaultAsync(x => x.CoachActivityId == id && x.CoachId == coachId, ct);
            if (a is null) return ResponseContract<bool>.NotFound("La actividad no existe.");
            context.CoachActivities.Remove(a);
            await context.SaveChangesAsync(ct);
            return ResponseContract<bool>.Ok(true, "Actividad eliminada");
        }

        private static string Display(string? first, string? last, string? fallback)
        {
            var full = $"{first} {last}".Trim();
            return full.Length > 0 ? full : string.IsNullOrWhiteSpace(fallback) ? "Atleta" : fallback;
        }

        private static CoachActivityDto ToDto(CoachActivity a) => new()
        {
            ActivityId = a.CoachActivityId,
            TeamId = a.TeamId,
            Title = a.Title,
            Type = a.Type,
            StartAt = a.StartAt,
            EndAt = a.EndAt,
            AllDay = a.AllDay,
            Location = a.Location,
            Notes = a.Notes,
        };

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
    }
}
