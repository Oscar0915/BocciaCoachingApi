using System.Collections.Concurrent;
using System.Text.Json;
using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Macrocycle;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Interfaces;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Planning
{
    // ── DTOs ─────────────────────────────────────────────────────────

    public sealed class MacroCoachDto
    {
        public Guid UserId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? TeamName { get; set; }
        /// <summary>ES: club | liga | regional | federacion.</summary>
        public string TeamLevel { get; set; } = TeamLevels.Club;
        public bool Verified { get; set; }
        public bool IsEditor { get; set; }
    }

    public sealed class MacroCollabDto
    {
        public Guid MacrocycleId { get; set; }
        public Guid AthleteId { get; set; }
        public string AthleteName { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public bool Archived { get; set; }
        /// <summary>ES: El usuario puede editar el macro (es quien lo edita o es administrador).</summary>
        public bool CanEdit { get; set; }
        public MacroCoachDto? Editor { get; set; }
        public List<MacroCoachDto> Coaches { get; set; } = new();
        /// <summary>ES: Entrenador al que se le ofreció la edición (esperando que acepte).</summary>
        public MacroCoachDto? PendingEditor { get; set; }
        public bool TransferOfferedToMe { get; set; }
        public int PendingRequests { get; set; }
        public int Comments { get; set; }
    }

    public sealed class CreateChangeRequestDto
    {
        /// <summary>ES: week | meso | event | general.</summary>
        public string TargetKind { get; set; } = "general";
        public Guid? TargetId { get; set; }
        public string TargetLabel { get; set; } = string.Empty;
        /// <summary>ES: week | load | micro_type | event_add | other.</summary>
        public string Field { get; set; } = "other";
        public string? CurrentValue { get; set; }
        public string ProposedValue { get; set; } = string.Empty;
        public double? ProposedLoad { get; set; }
        public Guid? ProposedMicroTypeId { get; set; }
        /// <summary>ES: Semana propuesta (tipo, pico y distribución) cuando Field = week.</summary>
        public UpdateMicrocycleDto? Week { get; set; }
        public AddMacrocycleEventDto? Event { get; set; }
        public string Reason { get; set; } = string.Empty;
    }

    public sealed class ChangeRequestDto
    {
        public Guid ChangeRequestId { get; set; }
        public MacroCoachDto Requester { get; set; } = new();
        public string TargetKind { get; set; } = "general";
        public Guid? TargetId { get; set; }
        public string TargetLabel { get; set; } = string.Empty;
        public string Field { get; set; } = "other";
        public string? CurrentValue { get; set; }
        public string ProposedValue { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public string Status { get; set; } = "pending";
        public string? DecidedByName { get; set; }
        public DateTime? DecidedAt { get; set; }
        public string? DecisionNote { get; set; }
        /// <summary>ES: Se aplicó sola al aceptarla (false: quien edita la aplica a mano).</summary>
        public bool AutoApplies { get; set; }
        public int Comments { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public sealed class DecideChangeRequestDto
    {
        public bool Accept { get; set; }
        public string? Note { get; set; }
    }

    public sealed class MacroCommentDto
    {
        public Guid CommentId { get; set; }
        public Guid? ChangeRequestId { get; set; }
        public Guid AuthorId { get; set; }
        public string AuthorName { get; set; } = string.Empty;
        public string AuthorLevel { get; set; } = TeamLevels.Club;
        public bool AuthorVerified { get; set; }
        public bool Mine { get; set; }
        public string Text { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    public sealed class MacroCommentsPageDto
    {
        public List<MacroCommentDto> Items { get; set; } = new();
        /// <summary>ES: Hora del servidor: el cliente la envía como "after" en la siguiente espera.</summary>
        public DateTime ServerTime { get; set; }
        /// <summary>ES: Última modificación de las solicitudes: si cambia, el cliente las recarga.</summary>
        public DateTime? RequestsStamp { get; set; }
    }

    public sealed class PostCommentDto
    {
        public string Text { get; set; } = string.Empty;
        public Guid? ChangeRequestId { get; set; }
    }

    public sealed class TransferEditDto
    {
        public Guid ToCoachId { get; set; }
    }

    public sealed class RespondTransferDto
    {
        public bool Accept { get; set; }
    }

    // ── Señal para los chats en vivo ──────────────────────────────────

    /// <summary>
    /// ES: Avisa a las esperas largas (long polling) que hay mensajes nuevos en un macro. Vive en memoria
    /// (una instancia de la API); si no llega aviso, la espera termina sola y el cliente vuelve a preguntar.
    /// </summary>
    public sealed class MacroChatSignal
    {
        private readonly ConcurrentDictionary<Guid, TaskCompletionSource> _waiters = new();

        public Task WaitTask(Guid macroId) =>
            _waiters.GetOrAdd(macroId, _ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).Task;

        public void Notify(Guid macroId)
        {
            if (_waiters.TryRemove(macroId, out var tcs)) tcs.TrySetResult();
        }
    }

    // ── Servicio ─────────────────────────────────────────────────────

    public interface IMacrocycleCollabService
    {
        Task<bool> CanViewAsync(Guid userId, Guid macroId, CancellationToken ct = default);
        /// <summary>ES: null si puede editar; si no, el mensaje para el usuario.</summary>
        Task<string?> DenyEditAsync(Guid userId, Guid macroId, CancellationToken ct = default);

        Task<ResponseContract<MacroCollabDto>> GetAsync(Guid userId, Guid macroId, CancellationToken ct = default);
        Task<ResponseContract<List<ChangeRequestDto>>> RequestsAsync(Guid userId, Guid macroId, CancellationToken ct = default);
        Task<ResponseContract<ChangeRequestDto>> CreateRequestAsync(Guid userId, Guid macroId, CreateChangeRequestDto dto, CancellationToken ct = default);
        Task<ResponseContract<ChangeRequestDto>> DecideAsync(Guid userId, Guid requestId, DecideChangeRequestDto dto, CancellationToken ct = default);
        Task<ResponseContract<bool>> CancelRequestAsync(Guid userId, Guid requestId, CancellationToken ct = default);

        Task<ResponseContract<MacroCommentsPageDto>> CommentsAsync(Guid userId, Guid macroId, DateTime? after, int waitSeconds, CancellationToken ct = default);
        Task<ResponseContract<MacroCommentDto>> PostCommentAsync(Guid userId, Guid macroId, PostCommentDto dto, CancellationToken ct = default);

        Task<ResponseContract<MacroCollabDto>> OfferEditAsync(Guid userId, Guid macroId, Guid toCoachId, CancellationToken ct = default);
        Task<ResponseContract<MacroCollabDto>> RespondEditAsync(Guid userId, Guid macroId, bool accept, CancellationToken ct = default);
        Task<ResponseContract<MacroCollabDto>> ArchiveAsync(Guid userId, Guid macroId, bool archive, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Un macro activo por atleta, visible para todos sus entrenadores. Solo quien lo edita (quien lo
    /// creó, o a quien se le pasó la edición) lo cambia; los demás comentan en el chat del macro y envían
    /// solicitudes de cambio. Los comentarios llegan en vivo con espera larga (long polling).
    /// </summary>
    public sealed class MacrocycleCollabService(
        ApplicationDbContext context,
        IMacrocycleService macros,
        INotifier notifier,
        MacroChatSignal signal) : IMacrocycleCollabService
    {
        public const string Target = "macro-collab";
        private static string TargetOf(Guid macroId) => $"{Target}:{macroId}";
        private static string Name(string? f, string? l) => $"{f} {l}".Trim();
        private static DateTime Utc(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc);

        private Task<bool> IsAdminAsync(Guid userId, CancellationToken ct) =>
            context.UserRoles.AsNoTracking().AnyAsync(r => r.UserId == userId && r.RolId == RoleIds.Admin, ct);

        /// <summary>ES: Entrenadores del atleta: dueños o staff (con rol entrenador) de sus equipos activos.</summary>
        private async Task<List<MacroCoachDto>> CoachesOfAthleteAsync(Guid athleteId, CancellationToken ct)
        {
            var teamIds = await context.TeamsUsers.AsNoTracking()
                .Where(tu => tu.UserId == athleteId && tu.Status)
                .Select(tu => tu.TeamId)
                .ToListAsync(ct);
            if (teamIds.Count == 0) return new();
            var teams = await context.Teams.AsNoTracking()
                .Where(t => teamIds.Contains(t.TeamId) && t.Status != false)
                .Select(t => new { t.TeamId, t.CoachId, t.NameTeam, t.Level })
                .ToListAsync(ct);
            var staff = await context.TeamsUsers.AsNoTracking()
                .Where(tu => teamIds.Contains(tu.TeamId) && tu.Status && tu.UserId != athleteId &&
                             tu.User!.UserRoles!.Any(r => r.RolId == RoleIds.Coach))
                .Select(tu => new { tu.TeamId, tu.UserId })
                .ToListAsync(ct);
            var pairs = teams.Select(t => (t.CoachId, t.TeamId))
                .Concat(staff.Select(s => (CoachId: s.UserId, s.TeamId)))
                .ToList();
            // Si entrena al atleta en varios equipos, se muestra el de mayor nivel.
            static int Rank(string? level) => TeamLevels.Normalize(level) switch
            {
                TeamLevels.Federacion => 4, TeamLevels.Regional => 3, TeamLevels.Liga => 2, _ => 1,
            };
            var byCoach = pairs.GroupBy(p => p.CoachId)
                .ToDictionary(g => g.Key, g => g
                    .Select(p => teams.First(t => t.TeamId == p.TeamId))
                    .OrderByDescending(t => Rank(t.Level))
                    .First());
            var ids = byCoach.Keys.ToList();
            var users = await context.Users.AsNoTracking()
                .Where(u => ids.Contains(u.UserId) && u.DeletedAt == null)
                .Select(u => new { u.UserId, u.FirstName, u.LastName, u.VerifiedAt })
                .ToListAsync(ct);
            return users.Select(u => new MacroCoachDto
            {
                UserId = u.UserId,
                Name = Name(u.FirstName, u.LastName),
                TeamName = byCoach[u.UserId].NameTeam,
                TeamLevel = TeamLevels.Normalize(byCoach[u.UserId].Level),
                Verified = u.VerifiedAt != null,
            }).OrderBy(c => c.Name).ToList();
        }

        private async Task<MacroCoachDto> CoachCardAsync(Guid userId, List<MacroCoachDto> coaches, CancellationToken ct)
        {
            var known = coaches.FirstOrDefault(c => c.UserId == userId);
            if (known != null) return known;
            var u = await context.Users.AsNoTracking().Where(x => x.UserId == userId)
                .Select(x => new { x.FirstName, x.LastName, x.VerifiedAt }).FirstOrDefaultAsync(ct);
            return new MacroCoachDto { UserId = userId, Name = u == null ? "Entrenador" : Name(u.FirstName, u.LastName), Verified = u?.VerifiedAt != null };
        }

        public async Task<bool> CanViewAsync(Guid userId, Guid macroId, CancellationToken ct = default)
        {
            var m = await context.Macrocycles.AsNoTracking().Where(x => x.MacrocycleId == macroId)
                .Select(x => new { x.CoachId, x.AthleteId, x.TeamId }).FirstOrDefaultAsync(ct);
            if (m == null) return false;
            if (m.AthleteId == userId) return true;
            if (await IsAdminAsync(userId, ct)) return true;
            // Lo ven sus entrenadores actuales (la planificación acompaña al atleta). Quien hizo el macro
            // solo mientras el atleta siga en ese equipo.
            if (m.CoachId == userId && !(await context.FormerAthletesAsync(m.TeamId, ct)).Contains(m.AthleteId))
                return true;
            return (await CoachesOfAthleteAsync(m.AthleteId, ct)).Any(c => c.UserId == userId);
        }

        public async Task<string?> DenyEditAsync(Guid userId, Guid macroId, CancellationToken ct = default)
        {
            var m = await context.Macrocycles.AsNoTracking().Where(x => x.MacrocycleId == macroId)
                .Select(x => new { x.CoachId, x.ArchivedAt, x.TeamId, x.AthleteId, CoachFirst = x.Coach!.FirstName, CoachLast = x.Coach!.LastName })
                .FirstOrDefaultAsync(ct);
            if (m == null) return "El macrociclo no existe.";
            // Si el atleta salió del equipo, el macro queda como historial: nadie lo edita.
            if ((await context.FormerAthletesAsync(m.TeamId, ct)).Contains(m.AthleteId) && !await IsAdminAsync(userId, ct))
                return "El deportista ya no hace parte del equipo de este macro: queda como historial y no se puede editar.";
            if (m.CoachId == userId || await IsAdminAsync(userId, ct)) return null;
            return $"Este macro lo edita {Name(m.CoachFirst, m.CoachLast)}. Envíale una solicitud de cambio o coméntalo en el chat del macro.";
        }

        public async Task<ResponseContract<MacroCollabDto>> GetAsync(Guid userId, Guid macroId, CancellationToken ct = default)
        {
            var m = await context.Macrocycles.AsNoTracking().FirstOrDefaultAsync(x => x.MacrocycleId == macroId, ct);
            if (m == null || !await CanViewAsync(userId, macroId, ct))
                return ResponseContract<MacroCollabDto>.NotFound("El macrociclo no existe o no tienes acceso.");
            var coaches = await CoachesOfAthleteAsync(m.AthleteId, ct);
            var editor = await CoachCardAsync(m.CoachId, coaches, ct);
            editor.IsEditor = true;
            if (coaches.All(c => c.UserId != editor.UserId)) coaches.Insert(0, editor);
            foreach (var c in coaches) c.IsEditor = c.UserId == m.CoachId;
            return ResponseContract<MacroCollabDto>.Ok(new MacroCollabDto
            {
                MacrocycleId = m.MacrocycleId,
                AthleteId = m.AthleteId,
                AthleteName = m.AthleteName,
                Name = m.Name,
                Archived = m.ArchivedAt != null,
                CanEdit = await DenyEditAsync(userId, macroId, ct) == null,
                Editor = editor,
                Coaches = coaches.OrderByDescending(c => c.IsEditor).ThenBy(c => c.Name).ToList(),
                PendingEditor = m.PendingEditorId is { } p ? await CoachCardAsync(p, coaches, ct) : null,
                TransferOfferedToMe = m.PendingEditorId == userId,
                PendingRequests = await context.MacrocycleChangeRequests.CountAsync(r => r.MacrocycleId == macroId && r.Status == "pending", ct),
                Comments = await context.MacrocycleComments.CountAsync(c => c.MacrocycleId == macroId, ct),
            });
        }

        // ── Solicitudes de cambio ────────────────────────────────────

        private static bool AutoApplies(MacrocycleChangeRequest r) =>
            (r.Field == "week" && r.TargetId != null && !string.IsNullOrWhiteSpace(r.PayloadJson)) ||
            (r.Field == "load" && r.ProposedLoad != null && r.TargetId != null) ||
            (r.Field == "micro_type" && r.ProposedMicroTypeId != null && r.TargetId != null) ||
            (r.Field == "event_add" && !string.IsNullOrWhiteSpace(r.PayloadJson));

        private async Task<ChangeRequestDto> MapAsync(MacrocycleChangeRequest r, List<MacroCoachDto> coaches, CancellationToken ct)
        {
            string? decidedBy = null;
            if (r.DecidedById is { } d) decidedBy = (await CoachCardAsync(d, coaches, ct)).Name;
            return new ChangeRequestDto
            {
                ChangeRequestId = r.MacrocycleChangeRequestId,
                Requester = await CoachCardAsync(r.RequesterId, coaches, ct),
                TargetKind = r.TargetKind,
                TargetId = r.TargetId,
                TargetLabel = r.TargetLabel,
                Field = r.Field,
                CurrentValue = r.CurrentValue,
                ProposedValue = r.ProposedValue,
                Reason = r.Reason,
                Status = r.Status,
                DecidedByName = decidedBy,
                DecidedAt = r.DecidedAt is { } da ? Utc(da) : null,
                DecisionNote = r.DecisionNote,
                AutoApplies = AutoApplies(r),
                Comments = await context.MacrocycleComments.CountAsync(c => c.ChangeRequestId == r.MacrocycleChangeRequestId, ct),
                CreatedAt = Utc(r.CreatedAt),
            };
        }

        public async Task<ResponseContract<List<ChangeRequestDto>>> RequestsAsync(Guid userId, Guid macroId, CancellationToken ct = default)
        {
            var m = await context.Macrocycles.AsNoTracking().Where(x => x.MacrocycleId == macroId)
                .Select(x => new { x.AthleteId }).FirstOrDefaultAsync(ct);
            if (m == null || !await CanViewAsync(userId, macroId, ct))
                return ResponseContract<List<ChangeRequestDto>>.NotFound("El macrociclo no existe o no tienes acceso.");
            var coaches = await CoachesOfAthleteAsync(m.AthleteId, ct);
            var rows = await context.MacrocycleChangeRequests.AsNoTracking()
                .Where(r => r.MacrocycleId == macroId && r.Status != "cancelled")
                .OrderBy(r => r.Status == "pending" ? 0 : 1).ThenByDescending(r => r.CreatedAt)
                .Take(100)
                .ToListAsync(ct);
            var list = new List<ChangeRequestDto>();
            foreach (var r in rows) list.Add(await MapAsync(r, coaches, ct));
            return ResponseContract<List<ChangeRequestDto>>.Ok(list);
        }

        public async Task<ResponseContract<ChangeRequestDto>> CreateRequestAsync(
            Guid userId, Guid macroId, CreateChangeRequestDto dto, CancellationToken ct = default)
        {
            var m = await context.Macrocycles.AsNoTracking().FirstOrDefaultAsync(x => x.MacrocycleId == macroId, ct);
            if (m == null || !await CanViewAsync(userId, macroId, ct))
                return ResponseContract<ChangeRequestDto>.NotFound("El macrociclo no existe o no tienes acceso.");
            if (m.ArchivedAt != null) return ResponseContract<ChangeRequestDto>.Invalid("El macro está archivado.");
            if (m.CoachId == userId) return ResponseContract<ChangeRequestDto>.Invalid("Tú editas este macro: haz el cambio directamente.");
            var reason = (dto.Reason ?? "").Trim();
            if (reason.Length is < 3 or > 1000) return ResponseContract<ChangeRequestDto>.Invalid("Explica el motivo del cambio.");
            var field = (dto.Field ?? "other").Trim().ToLowerInvariant();
            if (field is not ("week" or "load" or "micro_type" or "event_add" or "other")) field = "other";
            var kind = (dto.TargetKind ?? "general").Trim().ToLowerInvariant();
            if (kind is not ("week" or "meso" or "event" or "general")) kind = "general";

            // El destino debe ser de este macro.
            if (dto.TargetId is { } target)
            {
                var ok = kind switch
                {
                    "week" => await context.Microcycles.AnyAsync(x => x.MicrocycleId == target && x.MacrocycleId == macroId, ct),
                    "meso" => await context.Mesocycles.AnyAsync(x => x.MesocycleId == target && x.MacrocycleId == macroId, ct),
                    _ => true,
                };
                if (!ok) return ResponseContract<ChangeRequestDto>.Invalid("La semana o el mesociclo no son de este macro.");
            }
            double? load = null;
            if (field == "load")
            {
                if (dto.ProposedLoad is not { } l || l <= 0 || l > 1.5)
                    return ResponseContract<ChangeRequestDto>.Invalid("Indica la carga propuesta.");
                load = Math.Round(l, 3);
            }
            string? eventJson = null;
            if (field == "week")
            {
                if (kind != "week" || dto.TargetId == null || dto.Week == null)
                    return ResponseContract<ChangeRequestDto>.Invalid("Indica la semana y cómo debería quedar.");
                dto.Week.MicrocycleId = dto.TargetId.Value;
                dto.Week.MacrocycleId = macroId;
                eventJson = JsonSerializer.Serialize(dto.Week);
            }
            if (field == "event_add")
            {
                if (dto.Event == null || string.IsNullOrWhiteSpace(dto.Event.Name))
                    return ResponseContract<ChangeRequestDto>.Invalid("Completa el evento que propones.");
                dto.Event.MacrocycleId = macroId;
                eventJson = JsonSerializer.Serialize(dto.Event);
            }
            string Cut(string? s, int max) => (s ?? "").Trim() is var t && t.Length > max ? t[..max] : (s ?? "").Trim();

            var now = DateTime.UtcNow;
            var entity = new MacrocycleChangeRequest
            {
                MacrocycleChangeRequestId = Guid.NewGuid(),
                MacrocycleId = macroId,
                RequesterId = userId,
                TargetKind = kind,
                TargetId = dto.TargetId,
                TargetLabel = Cut(dto.TargetLabel, 120) is { Length: > 0 } lbl ? lbl : "General",
                Field = field,
                CurrentValue = string.IsNullOrWhiteSpace(dto.CurrentValue) ? null : Cut(dto.CurrentValue, 200),
                ProposedValue = Cut(dto.ProposedValue, 200),
                ProposedLoad = load,
                ProposedMicroTypeId = field == "micro_type" ? dto.ProposedMicroTypeId : null,
                PayloadJson = eventJson,
                Reason = reason,
                Status = "pending",
                CreatedAt = now,
                UpdatedAt = now,
            };
            if (entity.ProposedValue.Length == 0) return ResponseContract<ChangeRequestDto>.Invalid("Indica el cambio que propones.");
            context.MacrocycleChangeRequests.Add(entity);
            await context.SaveChangesAsync(ct);
            signal.Notify(macroId);

            var me = await context.Users.AsNoTracking().Where(u => u.UserId == userId)
                .Select(u => new { u.FirstName, u.LastName }).FirstOrDefaultAsync(ct);
            await notifier.NotifyAsync(m.CoachId, userId, NotificationKinds.Planning,
                $"Solicitud de cambio en el macro de {m.AthleteName}",
                $"{Name(me?.FirstName, me?.LastName)} propone: {entity.TargetLabel} · {entity.ProposedValue}.",
                macroId, ct, TargetOf(macroId));

            var coaches = await CoachesOfAthleteAsync(m.AthleteId, ct);
            return ResponseContract<ChangeRequestDto>.Ok(await MapAsync(entity, coaches, ct), "Solicitud enviada");
        }

        public async Task<ResponseContract<ChangeRequestDto>> DecideAsync(
            Guid userId, Guid requestId, DecideChangeRequestDto dto, CancellationToken ct = default)
        {
            var r = await context.MacrocycleChangeRequests.AsNoTracking()
                .FirstOrDefaultAsync(x => x.MacrocycleChangeRequestId == requestId, ct);
            if (r == null) return ResponseContract<ChangeRequestDto>.NotFound("La solicitud no existe.");
            var deny = await DenyEditAsync(userId, r.MacrocycleId, ct);
            if (deny != null) return ResponseContract<ChangeRequestDto>.Forbidden("Solo quien edita el macro decide sus solicitudes.");
            if (r.Status != "pending") return ResponseContract<ChangeRequestDto>.Invalid("Esta solicitud ya fue decidida.");
            var note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim();
            if (note is { Length: > 500 }) note = note[..500];
            if (!dto.Accept && note == null) return ResponseContract<ChangeRequestDto>.Invalid("Escribe el motivo del rechazo.");

            string? applyError = null;
            if (dto.Accept && AutoApplies(r))
            {
                if (r.Field == "week")
                {
                    var week = JsonSerializer.Deserialize<UpdateMicrocycleDto>(r.PayloadJson!);
                    if (week == null) applyError = "La semana propuesta no es válida.";
                    else
                    {
                        week.MicrocycleId = r.TargetId!.Value;
                        week.MacrocycleId = r.MacrocycleId;
                        var res = await macros.UpdateMicrocycle(week);
                        if (!res.Success) applyError = res.Message;
                    }
                }
                else if (r.Field is "load" or "micro_type")
                {
                    var res = await macros.UpdateMicrocycle(new UpdateMicrocycleDto
                    {
                        MicrocycleId = r.TargetId!.Value,
                        MacrocycleId = r.MacrocycleId,
                        LoadPercentage = r.Field == "load" ? r.ProposedLoad : null,
                        MicrocycleTypeId = r.Field == "micro_type" ? r.ProposedMicroTypeId : null,
                    });
                    if (!res.Success) applyError = res.Message;
                }
                else if (r.Field == "event_add")
                {
                    var ev = JsonSerializer.Deserialize<AddMacrocycleEventDto>(r.PayloadJson!);
                    if (ev == null) applyError = "El evento propuesto no es válido.";
                    else
                    {
                        ev.MacrocycleId = r.MacrocycleId;
                        var res = await macros.AddEvent(ev);
                        if (!res.Success) applyError = res.Message;
                    }
                }
            }
            if (applyError != null)
                return ResponseContract<ChangeRequestDto>.Invalid($"No se pudo aplicar el cambio: {applyError}");

            var now = DateTime.UtcNow;
            await context.MacrocycleChangeRequests.Where(x => x.MacrocycleChangeRequestId == requestId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.Status, dto.Accept ? "accepted" : "rejected")
                    .SetProperty(x => x.DecidedById, userId)
                    .SetProperty(x => x.DecidedAt, now)
                    .SetProperty(x => x.DecisionNote, note)
                    .SetProperty(x => x.UpdatedAt, now), ct);
            signal.Notify(r.MacrocycleId);

            var m = await context.Macrocycles.AsNoTracking().Where(x => x.MacrocycleId == r.MacrocycleId)
                .Select(x => new { x.AthleteId, x.AthleteName }).FirstAsync(ct);
            var coaches = await CoachesOfAthleteAsync(m.AthleteId, ct);
            var text = dto.Accept
                ? $"Se aceptó «{r.TargetLabel} · {r.ProposedValue}»{(AutoApplies(r) ? " y ya está aplicado" : "")}."
                : $"Se rechazó «{r.TargetLabel} · {r.ProposedValue}». Motivo: {note}";
            foreach (var c in coaches.Where(c => c.UserId != userId))
                await notifier.NotifyAsync(c.UserId, userId, NotificationKinds.Planning,
                    $"Macro de {m.AthleteName}: solicitud {(dto.Accept ? "aceptada" : "rechazada")}", text,
                    r.MacrocycleId, ct, TargetOf(r.MacrocycleId));

            r.Status = dto.Accept ? "accepted" : "rejected";
            r.DecidedById = userId;
            r.DecidedAt = now;
            r.DecisionNote = note;
            return ResponseContract<ChangeRequestDto>.Ok(await MapAsync(r, coaches, ct), dto.Accept ? "Solicitud aceptada" : "Solicitud rechazada");
        }

        public async Task<ResponseContract<bool>> CancelRequestAsync(Guid userId, Guid requestId, CancellationToken ct = default)
        {
            var r = await context.MacrocycleChangeRequests.AsNoTracking()
                .FirstOrDefaultAsync(x => x.MacrocycleChangeRequestId == requestId && x.RequesterId == userId, ct);
            if (r == null) return ResponseContract<bool>.NotFound("La solicitud no existe.");
            if (r.Status != "pending") return ResponseContract<bool>.Invalid("Esta solicitud ya fue decidida.");
            await context.MacrocycleChangeRequests.Where(x => x.MacrocycleChangeRequestId == requestId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, "cancelled").SetProperty(x => x.UpdatedAt, DateTime.UtcNow), ct);
            signal.Notify(r.MacrocycleId);
            return ResponseContract<bool>.Ok(true, "Solicitud retirada");
        }

        // ── Chat del macro (en vivo) ─────────────────────────────────

        private async Task<MacroCommentsPageDto> ReadCommentsAsync(Guid userId, Guid macroId, DateTime? after, List<MacroCoachDto> coaches, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var q = context.MacrocycleComments.AsNoTracking().Where(c => c.MacrocycleId == macroId);
            var rows = after is { } a
                ? await q.Where(c => c.CreatedAt > a).OrderBy(c => c.CreatedAt).Take(200).ToListAsync(ct)
                : (await q.OrderByDescending(c => c.CreatedAt).Take(200).ToListAsync(ct)).OrderBy(c => c.CreatedAt).ToList();
            var page = new MacroCommentsPageDto
            {
                ServerTime = Utc(now),
                RequestsStamp = await context.MacrocycleChangeRequests.AsNoTracking()
                    .Where(r => r.MacrocycleId == macroId)
                    .MaxAsync(r => (DateTime?)r.UpdatedAt, ct) is { } st ? Utc(st) : null,
            };
            foreach (var c in rows)
            {
                var author = await CoachCardAsync(c.AuthorId, coaches, ct);
                page.Items.Add(new MacroCommentDto
                {
                    CommentId = c.MacrocycleCommentId,
                    ChangeRequestId = c.ChangeRequestId,
                    AuthorId = c.AuthorId,
                    AuthorName = author.Name,
                    AuthorLevel = author.TeamLevel,
                    AuthorVerified = author.Verified,
                    Mine = c.AuthorId == userId,
                    Text = c.Text,
                    CreatedAt = Utc(c.CreatedAt),
                });
            }
            return page;
        }

        public async Task<ResponseContract<MacroCommentsPageDto>> CommentsAsync(
            Guid userId, Guid macroId, DateTime? after, int waitSeconds, CancellationToken ct = default)
        {
            var m = await context.Macrocycles.AsNoTracking().Where(x => x.MacrocycleId == macroId)
                .Select(x => new { x.AthleteId }).FirstOrDefaultAsync(ct);
            if (m == null || !await CanViewAsync(userId, macroId, ct))
                return ResponseContract<MacroCommentsPageDto>.NotFound("El macrociclo no existe o no tienes acceso.");
            var coaches = await CoachesOfAthleteAsync(m.AthleteId, ct);
            var since = after?.ToUniversalTime();
            var stamp0 = since;

            var page = await ReadCommentsAsync(userId, macroId, since, coaches, ct);
            var wait = Math.Clamp(waitSeconds, 0, 25);
            if (since == null || wait == 0 || page.Items.Count > 0 || (page.RequestsStamp > stamp0)) return ResponseContract<MacroCommentsPageDto>.Ok(page);

            // Espera larga: se toma la señal y se vuelve a mirar (por si llegó algo entre medias).
            var waiter = signal.WaitTask(macroId);
            page = await ReadCommentsAsync(userId, macroId, since, coaches, ct);
            if (page.Items.Count > 0 || page.RequestsStamp > stamp0) return ResponseContract<MacroCommentsPageDto>.Ok(page);
            try
            {
                await waiter.WaitAsync(TimeSpan.FromSeconds(wait), ct);
            }
            catch (TimeoutException) { }
            catch (OperationCanceledException) { }
            page = await ReadCommentsAsync(userId, macroId, since, coaches, ct);
            return ResponseContract<MacroCommentsPageDto>.Ok(page);
        }

        public async Task<ResponseContract<MacroCommentDto>> PostCommentAsync(
            Guid userId, Guid macroId, PostCommentDto dto, CancellationToken ct = default)
        {
            var m = await context.Macrocycles.AsNoTracking().FirstOrDefaultAsync(x => x.MacrocycleId == macroId, ct);
            if (m == null || !await CanViewAsync(userId, macroId, ct))
                return ResponseContract<MacroCommentDto>.NotFound("El macrociclo no existe o no tienes acceso.");
            var text = (dto.Text ?? "").Trim();
            if (text.Length == 0) return ResponseContract<MacroCommentDto>.Invalid("Escribe un mensaje.");
            if (text.Length > 2000) text = text[..2000];
            if (dto.ChangeRequestId is { } rid &&
                !await context.MacrocycleChangeRequests.AnyAsync(r => r.MacrocycleChangeRequestId == rid && r.MacrocycleId == macroId, ct))
                return ResponseContract<MacroCommentDto>.Invalid("La solicitud no es de este macro.");

            var comment = new MacrocycleComment
            {
                MacrocycleCommentId = Guid.NewGuid(),
                MacrocycleId = macroId,
                ChangeRequestId = dto.ChangeRequestId,
                AuthorId = userId,
                Text = text,
                CreatedAt = DateTime.UtcNow,
            };
            context.MacrocycleComments.Add(comment);
            await context.SaveChangesAsync(ct);
            signal.Notify(macroId);

            var coaches = await CoachesOfAthleteAsync(m.AthleteId, ct);
            var author = await CoachCardAsync(userId, coaches, ct);
            // Aviso (con su notificación push) a los demás; se agrupa si escriben seguido.
            var receivers = coaches.Select(c => c.UserId).Append(m.CoachId).Distinct().Where(id => id != userId);
            var preview = text.Length > 120 ? text[..120] + "…" : text;
            foreach (var r in receivers)
                await notifier.NotifyAsync(r, userId, NotificationKinds.Planning,
                    $"{author.Name} en el macro de {m.AthleteName}", preview, macroId, ct, TargetOf(macroId));

            return ResponseContract<MacroCommentDto>.Ok(new MacroCommentDto
            {
                CommentId = comment.MacrocycleCommentId,
                ChangeRequestId = comment.ChangeRequestId,
                AuthorId = userId,
                AuthorName = author.Name,
                AuthorLevel = author.TeamLevel,
                AuthorVerified = author.Verified,
                Mine = true,
                Text = text,
                CreatedAt = Utc(comment.CreatedAt),
            });
        }

        // ── Pasar la edición y archivar ──────────────────────────────

        public async Task<ResponseContract<MacroCollabDto>> OfferEditAsync(Guid userId, Guid macroId, Guid toCoachId, CancellationToken ct = default)
        {
            var deny = await DenyEditAsync(userId, macroId, ct);
            if (deny != null) return ResponseContract<MacroCollabDto>.Forbidden("Solo quien edita el macro puede pasar la edición.");
            var m = await context.Macrocycles.AsNoTracking().FirstAsync(x => x.MacrocycleId == macroId, ct);
            if (toCoachId == m.CoachId) return ResponseContract<MacroCollabDto>.Invalid("Ya editas este macro.");
            var coaches = await CoachesOfAthleteAsync(m.AthleteId, ct);
            var to = coaches.FirstOrDefault(c => c.UserId == toCoachId);
            if (to == null) return ResponseContract<MacroCollabDto>.Invalid("Solo puedes pasarle la edición a otro entrenador del atleta.");
            await context.Macrocycles.Where(x => x.MacrocycleId == macroId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.PendingEditorId, toCoachId).SetProperty(x => x.PendingEditorAt, DateTime.UtcNow), ct);
            await notifier.NotifyAsync(toCoachId, userId, NotificationKinds.Planning,
                $"Te ofrecen editar el macro de {m.AthleteName}",
                "Acepta para ser quien edita el macro; los demás entrenadores podrán seguir viéndolo y proponiendo cambios.",
                macroId, ct, TargetOf(macroId));
            return await GetAsync(userId, macroId, ct);
        }

        public async Task<ResponseContract<MacroCollabDto>> RespondEditAsync(Guid userId, Guid macroId, bool accept, CancellationToken ct = default)
        {
            var m = await context.Macrocycles.AsNoTracking().FirstOrDefaultAsync(x => x.MacrocycleId == macroId, ct);
            if (m == null) return ResponseContract<MacroCollabDto>.NotFound("El macrociclo no existe.");
            if (m.PendingEditorId != userId) return ResponseContract<MacroCollabDto>.Invalid("No tienes una oferta para editar este macro.");
            var previous = m.CoachId;
            if (accept)
                await context.Macrocycles.Where(x => x.MacrocycleId == macroId)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(x => x.CoachId, userId)
                        .SetProperty(x => x.PendingEditorId, (Guid?)null)
                        .SetProperty(x => x.PendingEditorAt, (DateTime?)null)
                        .SetProperty(x => x.UpdatedAt, DateTime.Now), ct);
            else
                await context.Macrocycles.Where(x => x.MacrocycleId == macroId)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(x => x.PendingEditorId, (Guid?)null)
                        .SetProperty(x => x.PendingEditorAt, (DateTime?)null), ct);
            await notifier.NotifyAsync(previous, userId, NotificationKinds.Planning,
                accept ? $"Ya no editas el macro de {m.AthleteName}" : $"No aceptaron editar el macro de {m.AthleteName}",
                accept ? "La edición pasó al entrenador que la aceptó. Puedes seguir viéndolo y proponiendo cambios." : "Sigues siendo quien lo edita.",
                macroId, ct, TargetOf(macroId));
            signal.Notify(macroId);
            return await GetAsync(userId, macroId, ct);
        }

        public async Task<ResponseContract<MacroCollabDto>> ArchiveAsync(Guid userId, Guid macroId, bool archive, CancellationToken ct = default)
        {
            var deny = await DenyEditAsync(userId, macroId, ct);
            if (deny != null) return ResponseContract<MacroCollabDto>.Forbidden(deny);
            var m = await context.Macrocycles.AsNoTracking().FirstAsync(x => x.MacrocycleId == macroId, ct);
            if (!archive)
            {
                var other = await context.Macrocycles.AsNoTracking()
                    .Where(x => x.AthleteId == m.AthleteId && x.MacrocycleId != macroId && x.ArchivedAt == null)
                    .Select(x => x.Name).FirstOrDefaultAsync(ct);
                if (other != null)
                    return ResponseContract<MacroCollabDto>.Invalid($"{m.AthleteName} ya tiene un macro activo («{other}»). Solo puede haber uno activo.");
            }
            await context.Macrocycles.Where(x => x.MacrocycleId == macroId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.ArchivedAt, archive ? DateTime.UtcNow : (DateTime?)null), ct);
            return await GetAsync(userId, macroId, ct);
        }
    }
}
