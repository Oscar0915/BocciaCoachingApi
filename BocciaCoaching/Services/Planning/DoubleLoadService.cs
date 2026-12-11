using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Planning
{
    // ── DTOs ─────────────────────────────────────────────────────────

    /// <summary>ES: Día de la semana en el que el atleta tiene compromiso con la Selección.</summary>
    public sealed class DoubleLoadDayDto
    {
        /// <summary>ES: lunes … domingo.</summary>
        public string Day { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        public Guid NationalTeamId { get; set; }
        public string NationalTeamName { get; set; } = string.Empty;
        /// <summary>ES: "Sesión de la Selección" o el evento ("Concentración: Bogotá").</summary>
        public string Detail { get; set; } = string.Empty;
        /// <summary>ES: sin_pedir | pendiente | aprobada | rechazada.</summary>
        public string Status { get; set; } = DoubleLoadService.NotRequested;
        public Guid? RequestId { get; set; }
        public string? DecisionNote { get; set; }
        /// <summary>ES: El día no se puede programar (sin autorización aprobada).</summary>
        public bool Blocked => Status != DoubleLoadRequest.Approved;
    }

    public sealed class CreateDoubleLoadRequestDto
    {
        public Guid MicrocycleId { get; set; }
        /// <summary>ES: lunes … domingo.</summary>
        public string Day { get; set; } = string.Empty;
        public string? Reason { get; set; }
    }

    public sealed class DecideDoubleLoadDto
    {
        public bool Approve { get; set; }
        public string? Note { get; set; }
    }

    public sealed class DoubleLoadRequestDto
    {
        public Guid RequestId { get; set; }
        public Guid AthleteId { get; set; }
        public string AthleteName { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        public Guid RequesterId { get; set; }
        public string RequesterName { get; set; } = string.Empty;
        public string RequesterTeamName { get; set; } = string.Empty;
        /// <summary>ES: club | liga | regional.</summary>
        public string RequesterTeamLevel { get; set; } = TeamLevels.Club;
        public Guid MicrocycleId { get; set; }
        public Guid NationalTeamId { get; set; }
        public string NationalTeamName { get; set; } = string.Empty;
        /// <summary>ES: Lo que la Selección tiene ese día.</summary>
        public string? NationalDetail { get; set; }
        /// <summary>ES: Lanzamientos que el equipo que pide quiere programar ese día (si ya los tiene en el plan).</summary>
        public string? Reason { get; set; }
        public string Status { get; set; } = DoubleLoadRequest.Pending;
        public string? DecidedByName { get; set; }
        public DateTime? DecidedAt { get; set; }
        public string? DecisionNote { get; set; }
        /// <summary>ES: El usuario es de la Selección y puede decidir.</summary>
        public bool CanDecide { get; set; }
        /// <summary>ES: El usuario la pidió y puede cancelarla.</summary>
        public bool CanCancel { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public sealed class DoubleLoadInboxDto
    {
        /// <summary>ES: Pedidas a mis equipos de Selección.</summary>
        public List<DoubleLoadRequestDto> Incoming { get; set; } = new();
        /// <summary>ES: Las que yo pedí.</summary>
        public List<DoubleLoadRequestDto> Outgoing { get; set; } = new();
        public int PendingIncoming { get; set; }
    }

    public interface IDoubleLoadService
    {
        /// <summary>ES: Días de la semana (que empieza en <paramref name="weekStart"/>) con compromiso de la Selección.</summary>
        Task<List<DoubleLoadDayDto>> WeekAsync(Guid athleteId, Guid teamId, DateTime weekStart, CancellationToken ct = default);

        Task<ResponseContract<DoubleLoadRequestDto>> CreateAsync(Guid userId, bool isAdmin, CreateDoubleLoadRequestDto dto, CancellationToken ct = default);
        Task<ResponseContract<DoubleLoadInboxDto>> InboxAsync(Guid userId, CancellationToken ct = default);
        Task<ResponseContract<DoubleLoadRequestDto>> DecideAsync(Guid userId, bool isAdmin, Guid requestId, DecideDoubleLoadDto dto, CancellationToken ct = default);
        Task<ResponseContract<bool>> CancelAsync(Guid userId, Guid requestId, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Bloqueo de doble carga. La Selección (equipo de nivel federación) tiene prioridad: si el atleta
    /// tiene sesión, competencia, concentración o campus con la Selección un día, los demás equipos
    /// (regional, liga, club) no pueden programarle sesión ese día hasta que un entrenador de la
    /// Selección lo autorice.
    /// </summary>
    public sealed class DoubleLoadService(
        ApplicationDbContext context,
        INotifier notifier,
        ILogger<DoubleLoadService> logger) : IDoubleLoadService
    {
        public const string NotRequested = "sin_pedir";
        public const string Target = "double-load";

        private static readonly string[] WeekDays =
            { "lunes", "martes", "miercoles", "jueves", "viernes", "sabado", "domingo" };

        private static readonly string[] BlockingEvents = { "competencia", "concentracion", "campus" };

        private static readonly string[] DayNames =
            { "lunes", "martes", "miércoles", "jueves", "viernes", "sábado", "domingo" };

        private static readonly string[] MonthNames =
            { "ene", "feb", "mar", "abr", "may", "jun", "jul", "ago", "sep", "oct", "nov", "dic" };

        /// <summary>ES: Posición del día en la semana (lunes = 0). -1 si no es un día válido.</summary>
        public static int DayIndex(string? day) => Array.IndexOf(WeekDays, Norm(day));

        /// <summary>ES: "lunes 7 dic".</summary>
        public static string DateLabel(DateTime d)
        {
            var i = ((int)d.DayOfWeek + 6) % 7;
            return $"{DayNames[i]} {d.Day} {MonthNames[d.Month - 1]}";
        }

        private static string Norm(string? v)
        {
            var s = (v ?? "").Trim().ToLowerInvariant();
            return s.Replace("á", "a").Replace("é", "e").Replace("í", "i").Replace("ó", "o").Replace("ú", "u");
        }

        private static string Name(string? f, string? l) => $"{f} {l}".Trim();

        // ══════════════════════════════════════════════════════════════
        // CONFLICTOS
        // ══════════════════════════════════════════════════════════════

        private sealed record Commitment(DateTime Date, Guid TeamId, string TeamName, string Detail);

        /// <summary>ES: Compromisos con la Selección entre <paramref name="from"/> y <paramref name="to"/> (fechas).</summary>
        private async Task<List<Commitment>> CommitmentsAsync(
            Guid athleteId, Guid teamId, DateTime from, DateTime to, CancellationToken ct)
        {
            // El equipo que planifica: si ya es Selección, no hay nada que pedir.
            var ownLevel = await context.Teams.AsNoTracking().Where(t => t.TeamId == teamId)
                .Select(t => t.Level).FirstOrDefaultAsync(ct);
            if (TeamLevels.Normalize(ownLevel) == TeamLevels.Federacion) return new();

            var memberOf = await context.TeamsUsers.AsNoTracking()
                .Where(tu => tu.UserId == athleteId && tu.Status && tu.TeamId != teamId)
                .Select(tu => tu.TeamId).ToListAsync(ct);
            if (memberOf.Count == 0) return new();
            var national = (await context.Teams.AsNoTracking()
                    .Where(t => memberOf.Contains(t.TeamId) && t.Status != false)
                    .Select(t => new { t.TeamId, t.NameTeam, t.Level }).ToListAsync(ct))
                .Where(t => TeamLevels.Normalize(t.Level) == TeamLevels.Federacion)
                .ToDictionary(t => t.TeamId, t => t.NameTeam ?? "Selección");
            if (national.Count == 0) return new();

            var nationalIds = national.Keys.ToList();
            var macros = await context.Macrocycles.AsNoTracking()
                .Where(m => m.AthleteId == athleteId && nationalIds.Contains(m.TeamId) && m.ArchivedAt == null &&
                            m.StartDate <= to.AddDays(1) && m.EndDate >= from)
                .Select(m => new { m.MacrocycleId, m.TeamId }).ToListAsync(ct);
            if (macros.Count == 0) return new();
            var macroTeam = macros.ToDictionary(m => m.MacrocycleId, m => m.TeamId);
            var macroIds = macroTeam.Keys.ToList();

            var result = new List<Commitment>();

            var sessions = await context.TrainingSessions.AsNoTracking()
                .Where(s => macroIds.Contains(s.Microcycle!.MacrocycleId) &&
                            s.Microcycle.StartDate <= to.AddDays(1) && s.Microcycle.EndDate >= from &&
                            s.Status != "cancelada")
                .Select(s => new { s.DayOfWeek, s.Microcycle!.StartDate, s.Microcycle.MacrocycleId })
                .ToListAsync(ct);
            foreach (var s in sessions)
            {
                var i = DayIndex(s.DayOfWeek);
                if (i < 0) continue;
                var date = s.StartDate.Date.AddDays(i);
                if (date < from || date > to) continue;
                var team = macroTeam[s.MacrocycleId];
                result.Add(new Commitment(date, team, national[team], "Sesión de la Selección"));
            }

            var events = await context.MacrocycleEvents.AsNoTracking()
                .Where(e => macroIds.Contains(e.MacrocycleId) && BlockingEvents.Contains(e.Type) &&
                            e.StartDate <= to.AddDays(1) && e.EndDate >= from)
                .Select(e => new { e.MacrocycleId, e.Type, e.Name, e.StartDate, e.EndDate })
                .ToListAsync(ct);
            foreach (var e in events)
            {
                var label = e.Type switch
                {
                    "competencia" => "Competencia",
                    "concentracion" => "Concentración",
                    _ => "Campus",
                };
                var detail = string.IsNullOrWhiteSpace(e.Name) ? label : $"{label}: {e.Name}";
                for (var d = e.StartDate.Date; d <= e.EndDate.Date; d = d.AddDays(1))
                {
                    if (d < from || d > to) continue;
                    var team = macroTeam[e.MacrocycleId];
                    result.Add(new Commitment(d, team, national[team], detail));
                }
            }

            // Un renglón por día: el evento pesa más que la sesión.
            return result
                .GroupBy(c => c.Date)
                .Select(g => g.OrderBy(c => c.Detail.StartsWith("Sesión") ? 1 : 0).First())
                .OrderBy(c => c.Date)
                .ToList();
        }

        public async Task<List<DoubleLoadDayDto>> WeekAsync(Guid athleteId, Guid teamId, DateTime weekStart, CancellationToken ct = default)
        {
            var from = weekStart.Date;
            var to = from.AddDays(6);
            var commitments = await CommitmentsAsync(athleteId, teamId, from, to, ct);
            if (commitments.Count == 0) return new();

            var requests = await context.DoubleLoadRequests.AsNoTracking()
                .Where(r => r.AthleteId == athleteId && r.RequesterTeamId == teamId &&
                            r.Date >= from && r.Date <= to && r.Status != DoubleLoadRequest.Cancelled)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync(ct);

            return commitments.Select(c =>
            {
                var req = requests.FirstOrDefault(r => r.Date.Date == c.Date && r.NationalTeamId == c.TeamId)
                          ?? requests.FirstOrDefault(r => r.Date.Date == c.Date);
                return new DoubleLoadDayDto
                {
                    Day = WeekDays[(int)(c.Date - from).TotalDays],
                    Date = c.Date,
                    NationalTeamId = c.TeamId,
                    NationalTeamName = c.TeamName,
                    Detail = c.Detail,
                    Status = req?.Status ?? NotRequested,
                    RequestId = req?.DoubleLoadRequestId,
                    DecisionNote = req?.DecisionNote,
                };
            }).ToList();
        }

        // ══════════════════════════════════════════════════════════════
        // SOLICITUDES
        // ══════════════════════════════════════════════════════════════

        /// <summary>ES: Entrenadores de un equipo: dueño y staff con rol entrenador.</summary>
        private async Task<List<Guid>> CoachesOfTeamAsync(Guid teamId, CancellationToken ct)
        {
            var owner = await context.Teams.AsNoTracking().Where(t => t.TeamId == teamId)
                .Select(t => t.CoachId).FirstOrDefaultAsync(ct);
            var staff = await context.TeamsUsers.AsNoTracking()
                .Where(tu => tu.TeamId == teamId && tu.Status &&
                             tu.User!.UserRoles!.Any(r => r.RolId == RoleIds.Coach))
                .Select(tu => tu.UserId).ToListAsync(ct);
            return staff.Append(owner).Where(id => id != Guid.Empty).Distinct().ToList();
        }

        private async Task<List<Guid>> MyNationalTeamsAsync(Guid userId, CancellationToken ct)
        {
            var staffOf = await context.TeamsUsers.AsNoTracking()
                .Where(tu => tu.UserId == userId && tu.Status).Select(tu => tu.TeamId).ToListAsync(ct);
            var teams = await context.Teams.AsNoTracking()
                .Where(t => t.Status != false && (t.CoachId == userId || staffOf.Contains(t.TeamId)))
                .Select(t => new { t.TeamId, t.Level }).ToListAsync(ct);
            return teams.Where(t => TeamLevels.Normalize(t.Level) == TeamLevels.Federacion)
                .Select(t => t.TeamId).ToList();
        }

        public async Task<ResponseContract<DoubleLoadRequestDto>> CreateAsync(
            Guid userId, bool isAdmin, CreateDoubleLoadRequestDto dto, CancellationToken ct = default)
        {
            try
            {
                var i = DayIndex(dto.Day);
                if (i < 0) return ResponseContract<DoubleLoadRequestDto>.Invalid("El día no es válido.");
                if (dto.Reason?.Length > 500)
                    return ResponseContract<DoubleLoadRequestDto>.Invalid("El motivo no puede superar 500 caracteres.");

                var micro = await context.Microcycles.AsNoTracking()
                    .Where(m => m.MicrocycleId == dto.MicrocycleId && m.Macrocycle != null)
                    .Select(m => new { m.StartDate, m.Macrocycle!.AthleteId, m.Macrocycle.TeamId, m.Macrocycle.CoachId })
                    .FirstOrDefaultAsync(ct);
                if (micro is null) return ResponseContract<DoubleLoadRequestDto>.NotFound("La semana no existe.");
                if (!isAdmin && micro.CoachId != userId && !(await CoachesOfTeamAsync(micro.TeamId, ct)).Contains(userId))
                    return ResponseContract<DoubleLoadRequestDto>.Forbidden("Solo el entrenador del equipo puede pedir la autorización.");

                var date = micro.StartDate.Date.AddDays(i);
                var week = await WeekAsync(micro.AthleteId, micro.TeamId, micro.StartDate, ct);
                var day = week.FirstOrDefault(d => d.Date == date);
                if (day is null)
                    return ResponseContract<DoubleLoadRequestDto>.Invalid("Ese día el atleta no tiene compromiso con la Selección: no necesita autorización.");
                if (day.Status is DoubleLoadRequest.Pending or DoubleLoadRequest.Approved)
                    return ResponseContract<DoubleLoadRequestDto>.Invalid(day.Status == DoubleLoadRequest.Approved
                        ? "Ese día ya está autorizado."
                        : "Ya hay una solicitud pendiente para ese día.");

                var now = DateTime.Now;
                var request = new DoubleLoadRequest
                {
                    AthleteId = micro.AthleteId,
                    Date = date,
                    RequesterId = userId,
                    RequesterTeamId = micro.TeamId,
                    MicrocycleId = dto.MicrocycleId,
                    NationalTeamId = day.NationalTeamId,
                    Reason = string.IsNullOrWhiteSpace(dto.Reason) ? null : dto.Reason.Trim(),
                    Status = DoubleLoadRequest.Pending,
                    CreatedAt = now,
                    UpdatedAt = now,
                };
                context.DoubleLoadRequests.Add(request);
                await context.SaveChangesAsync(ct);

                var mapped = (await MapAsync(new List<DoubleLoadRequest> { request }, userId, ct)).First();
                foreach (var coach in await CoachesOfTeamAsync(day.NationalTeamId, ct))
                {
                    if (coach == userId) continue;
                    await notifier.NotifyAsync(coach, userId, NotificationKinds.Planning,
                        "Autorización de doble carga",
                        $"{mapped.RequesterName} ({mapped.RequesterTeamName}) pide programar a {mapped.AthleteName} el {DateLabel(date)}, día con {day.Detail.ToLowerInvariant()}.",
                        request.DoubleLoadRequestId, ct, Target);
                }
                return ResponseContract<DoubleLoadRequestDto>.Ok(mapped, "Solicitud enviada a la Selección");
            }
            catch (Exception e)
            {
                logger.LogError(e, "Error al pedir autorización de doble carga");
                return ResponseContract<DoubleLoadRequestDto>.Fail("No se pudo enviar la solicitud.");
            }
        }

        public async Task<ResponseContract<DoubleLoadInboxDto>> InboxAsync(Guid userId, CancellationToken ct = default)
        {
            try
            {
                var since = DateTime.Today.AddDays(-30);
                var national = await MyNationalTeamsAsync(userId, ct);
                var incoming = national.Count == 0
                    ? new List<DoubleLoadRequest>()
                    : await context.DoubleLoadRequests.AsNoTracking()
                        .Where(r => national.Contains(r.NationalTeamId) && r.Status != DoubleLoadRequest.Cancelled &&
                                    (r.Status == DoubleLoadRequest.Pending || r.Date >= since))
                        .OrderByDescending(r => r.CreatedAt).Take(100).ToListAsync(ct);
                var outgoing = await context.DoubleLoadRequests.AsNoTracking()
                    .Where(r => r.RequesterId == userId && (r.Status == DoubleLoadRequest.Pending || r.Date >= since))
                    .OrderByDescending(r => r.CreatedAt).Take(100).ToListAsync(ct);

                var dto = new DoubleLoadInboxDto
                {
                    Incoming = await MapAsync(incoming, userId, ct, national),
                    Outgoing = await MapAsync(outgoing, userId, ct, national),
                };
                // Pendientes primero.
                dto.Incoming = dto.Incoming.OrderBy(r => r.Status == DoubleLoadRequest.Pending ? 0 : 1).ThenBy(r => r.Date).ToList();
                dto.PendingIncoming = dto.Incoming.Count(r => r.Status == DoubleLoadRequest.Pending);
                return ResponseContract<DoubleLoadInboxDto>.Ok(dto, "Autorizaciones de doble carga");
            }
            catch (Exception e)
            {
                logger.LogError(e, "Error al leer las autorizaciones de doble carga");
                return ResponseContract<DoubleLoadInboxDto>.Fail("No se pudieron cargar las autorizaciones.");
            }
        }

        public async Task<ResponseContract<DoubleLoadRequestDto>> DecideAsync(
            Guid userId, bool isAdmin, Guid requestId, DecideDoubleLoadDto dto, CancellationToken ct = default)
        {
            try
            {
                var request = await context.DoubleLoadRequests.FirstOrDefaultAsync(r => r.DoubleLoadRequestId == requestId, ct);
                if (request is null) return ResponseContract<DoubleLoadRequestDto>.NotFound("La solicitud no existe.");
                if (!isAdmin && !(await CoachesOfTeamAsync(request.NationalTeamId, ct)).Contains(userId))
                    return ResponseContract<DoubleLoadRequestDto>.Forbidden("Solo un entrenador de la Selección puede decidir.");
                if (request.Status != DoubleLoadRequest.Pending)
                    return ResponseContract<DoubleLoadRequestDto>.Invalid("La solicitud ya fue respondida.");
                if (!dto.Approve && string.IsNullOrWhiteSpace(dto.Note))
                    return ResponseContract<DoubleLoadRequestDto>.Invalid("Escribe el motivo del rechazo.");
                if (dto.Note?.Length > 500)
                    return ResponseContract<DoubleLoadRequestDto>.Invalid("La nota no puede superar 500 caracteres.");

                request.Status = dto.Approve ? DoubleLoadRequest.Approved : DoubleLoadRequest.Rejected;
                request.DecidedById = userId;
                request.DecidedAt = DateTime.Now;
                request.DecisionNote = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim();
                request.UpdatedAt = DateTime.Now;
                await context.SaveChangesAsync(ct);

                var mapped = (await MapAsync(new List<DoubleLoadRequest> { request }, userId, ct)).First();
                var verdict = dto.Approve ? "autorizó" : "no autorizó";
                var note = request.DecisionNote is null ? "" : $" Nota: {request.DecisionNote}";
                await notifier.NotifyAsync(request.RequesterId, userId, NotificationKinds.Planning,
                    dto.Approve ? "Doble carga autorizada" : "Doble carga rechazada",
                    $"{mapped.NationalTeamName} {verdict} programar a {mapped.AthleteName} el {DateLabel(request.Date)}.{note}",
                    request.DoubleLoadRequestId, ct, $"micro-plan:{request.MicrocycleId}");
                return ResponseContract<DoubleLoadRequestDto>.Ok(mapped, dto.Approve ? "Autorizada" : "Rechazada");
            }
            catch (Exception e)
            {
                logger.LogError(e, "Error al decidir la doble carga {Id}", requestId);
                return ResponseContract<DoubleLoadRequestDto>.Fail("No se pudo guardar la decisión.");
            }
        }

        public async Task<ResponseContract<bool>> CancelAsync(Guid userId, Guid requestId, CancellationToken ct = default)
        {
            try
            {
                var request = await context.DoubleLoadRequests.FirstOrDefaultAsync(r => r.DoubleLoadRequestId == requestId, ct);
                if (request is null) return ResponseContract<bool>.NotFound("La solicitud no existe.");
                if (request.RequesterId != userId)
                    return ResponseContract<bool>.Forbidden("Solo quien la pidió puede cancelarla.");
                if (request.Status != DoubleLoadRequest.Pending)
                    return ResponseContract<bool>.Invalid("Solo se cancelan solicitudes pendientes.");
                request.Status = DoubleLoadRequest.Cancelled;
                request.UpdatedAt = DateTime.Now;
                await context.SaveChangesAsync(ct);
                return ResponseContract<bool>.Ok(true, "Solicitud cancelada");
            }
            catch (Exception e)
            {
                logger.LogError(e, "Error al cancelar la doble carga {Id}", requestId);
                return ResponseContract<bool>.Fail("No se pudo cancelar la solicitud.");
            }
        }

        private async Task<List<DoubleLoadRequestDto>> MapAsync(
            List<DoubleLoadRequest> requests, Guid userId, CancellationToken ct, List<Guid>? myNational = null)
        {
            if (requests.Count == 0) return new();
            myNational ??= await MyNationalTeamsAsync(userId, ct);
            var userIds = requests.SelectMany(r => new[] { r.AthleteId, r.RequesterId, r.DecidedById ?? Guid.Empty })
                .Where(id => id != Guid.Empty).Distinct().ToList();
            var users = await context.Users.AsNoTracking().Where(u => userIds.Contains(u.UserId))
                .Select(u => new { u.UserId, u.FirstName, u.LastName })
                .ToDictionaryAsync(u => u.UserId, u => Name(u.FirstName, u.LastName), ct);
            var teamIds = requests.SelectMany(r => new[] { r.RequesterTeamId, r.NationalTeamId }).Distinct().ToList();
            var teams = await context.Teams.AsNoTracking().Where(t => teamIds.Contains(t.TeamId))
                .Select(t => new { t.TeamId, t.NameTeam, t.Level })
                .ToDictionaryAsync(t => t.TeamId, ct);

            var result = new List<DoubleLoadRequestDto>();
            foreach (var r in requests)
            {
                string? detail = null;
                if (r.Status == DoubleLoadRequest.Pending)
                {
                    var c = await CommitmentsAsync(r.AthleteId, r.RequesterTeamId, r.Date.Date, r.Date.Date, ct);
                    detail = c.FirstOrDefault()?.Detail;
                }
                result.Add(new DoubleLoadRequestDto
                {
                    RequestId = r.DoubleLoadRequestId,
                    AthleteId = r.AthleteId,
                    AthleteName = users.GetValueOrDefault(r.AthleteId, "Atleta"),
                    Date = r.Date,
                    RequesterId = r.RequesterId,
                    RequesterName = users.GetValueOrDefault(r.RequesterId, "Entrenador"),
                    RequesterTeamName = teams.TryGetValue(r.RequesterTeamId, out var rt) ? rt.NameTeam ?? "Equipo" : "Equipo",
                    RequesterTeamLevel = TeamLevels.Normalize(rt?.Level),
                    MicrocycleId = r.MicrocycleId,
                    NationalTeamId = r.NationalTeamId,
                    NationalTeamName = teams.TryGetValue(r.NationalTeamId, out var nt) ? nt.NameTeam ?? "Selección" : "Selección",
                    NationalDetail = detail,
                    Reason = r.Reason,
                    Status = r.Status,
                    DecidedByName = r.DecidedById is { } d ? users.GetValueOrDefault(d) : null,
                    DecidedAt = r.DecidedAt,
                    DecisionNote = r.DecisionNote,
                    CanDecide = r.Status == DoubleLoadRequest.Pending && myNational.Contains(r.NationalTeamId),
                    CanCancel = r.Status == DoubleLoadRequest.Pending && r.RequesterId == userId,
                    CreatedAt = r.CreatedAt,
                });
            }
            return result;
        }
    }
}
