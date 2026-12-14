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
    /// ES: Permiso para que un entrenador vea información de un atleta que no entrena (o de otros equipos).
    /// Lo inicia el entrenador que comparte, el que quiere ver o el atleta; siempre lo aprueba el atleta
    /// (si lo inicia él, queda aprobado). Puede durar un tiempo o cubrir evaluaciones concretas.
    /// </summary>
    [Table("DataShare")]
    public class DataShare
    {
        [Key]
        public Guid DataShareId { get; set; } = Guid.NewGuid();

        public Guid AthleteId { get; set; }

        /// <summary>ES: Entrenador que recibe el acceso.</summary>
        public Guid RecipientCoachId { get; set; }

        /// <summary>ES: Entrenador que comparte (null si lo inicia el atleta o quien quiere ver).</summary>
        public Guid? OwnerCoachId { get; set; }

        public Guid RequestedById { get; set; }

        /// <summary>ES: coach (comparte un entrenador) | recipient (lo pide quien quiere ver) | athlete.</summary>
        [MaxLength(12)]
        public string Initiator { get; set; } = "coach";

        /// <summary>ES: evaluations,wellness,training,achievements.</summary>
        [MaxLength(80)]
        public string Scopes { get; set; } = string.Empty;

        /// <summary>ES: period (acceso por un tiempo) | items (evaluaciones elegidas).</summary>
        [MaxLength(10)]
        public string Mode { get; set; } = "period";

        /// <summary>ES: Días de acceso desde que se aprueba; null = hasta que se quite.</summary>
        public int? DurationDays { get; set; }

        public DateTime? ExpiresAt { get; set; }

        /// <summary>ES: Evaluaciones elegidas: [{"kind":"strength","id":"..."}].</summary>
        public string? ItemsJson { get; set; }

        [MaxLength(300)]
        public string? Message { get; set; }

        /// <summary>ES: pending | approved | rejected | revoked | cancelled.</summary>
        [MaxLength(12)]
        public string Status { get; set; } = "pending";

        public DateTime CreatedAt { get; set; }
        public DateTime? DecidedAt { get; set; }
        public DateTime? RevokedAt { get; set; }
        public Guid? RevokedById { get; set; }
    }
}

namespace BocciaCoaching.Services.Sharing
{
    public static class DataShareRules
    {
        public const string ByCoach = "coach";
        public const string ByRecipient = "recipient";
        public const string ByAthlete = "athlete";

        public const string Period = "period";
        public const string Items = "items";

        public const string Pending = "pending";
        public const string Approved = "approved";
        public const string Rejected = "rejected";
        public const string Revoked = "revoked";
        public const string Cancelled = "cancelled";

        public const string Evaluations = "evaluations";
        public const string Wellness = "wellness";
        public const string Training = "training";
        public const string Achievements = "achievements";

        public static readonly string[] AllScopes = { Evaluations, Wellness, Training, Achievements };
        public static readonly int[] Durations = { 30, 90, 180 };
        public static readonly string[] EvaluationKinds = { "strength", "direction", "saremas" };

        public const int MaxItems = 50;

        public static List<string> ParseScopes(string? csv) =>
            (csv ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(s => s.ToLowerInvariant()).Where(AllScopes.Contains).Distinct().ToList();

        public static List<ShareItemRef> ParseItems(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new();
            try
            {
                return JsonSerializer.Deserialize<List<ShareItemRef>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                       ?? new();
            }
            catch (JsonException) { return new(); }
        }

        /// <summary>ES: Vigente: aprobado y sin vencer.</summary>
        public static bool IsActive(DataShare s, DateTime now) =>
            s.Status == Approved && (s.ExpiresAt == null || s.ExpiresAt > now);

        /// <summary>ES: Estado para mostrar (un aprobado vencido se muestra como vencido).</summary>
        public static string ShownStatus(DataShare s, DateTime now) =>
            s.Status == Approved && s.ExpiresAt != null && s.ExpiresAt <= now ? "expired" : s.Status;

        public static string ScopesLabel(IEnumerable<string> scopes) => string.Join(", ", scopes.Select(s => s switch
        {
            Evaluations => "evaluaciones",
            Wellness => "bienestar",
            Training => "entrenamientos",
            Achievements => "logros y perfil",
            _ => s,
        }));

        /// <summary>ES: Error de validación o null.</summary>
        public static string? Validate(CreateDataShareDto dto)
        {
            var scopes = ParseScopes(string.Join(',', dto.Scopes ?? new List<string>()));
            var mode = (dto.Mode ?? Period).Trim().ToLowerInvariant();
            if (mode != Period && mode != Items) return "Elige cómo se comparte.";
            if (mode == Items)
            {
                var items = dto.Items ?? new();
                if (items.Count == 0) return "Elige al menos una evaluación.";
                if (items.Count > MaxItems) return $"Puedes elegir máximo {MaxItems} evaluaciones.";
                if (items.Any(i => !EvaluationKinds.Contains((i.Kind ?? string.Empty).ToLowerInvariant()) || i.Id == Guid.Empty))
                    return "Una de las evaluaciones no es válida.";
            }
            else
            {
                if (scopes.Count == 0) return "Elige qué información compartir.";
                if (dto.DurationDays != null && !Durations.Contains(dto.DurationDays.Value))
                    return "La duración debe ser de 30, 90 o 180 días, o hasta que se quite.";
            }
            if ((dto.Message ?? string.Empty).Trim().Length > 300) return "El mensaje admite máximo 300 caracteres.";
            return null;
        }
    }

    // ── DTO ──

    public sealed class ShareItemRef
    {
        public string Kind { get; set; } = string.Empty;
        public Guid Id { get; set; }
    }

    public sealed class CreateDataShareDto
    {
        public Guid AthleteId { get; set; }

        /// <summary>ES: Quién recibe el acceso. Si quien llama pide ver (Request), se ignora: es él.</summary>
        public Guid? RecipientCoachId { get; set; }

        /// <summary>ES: True = quien llama pide ver la información del atleta.</summary>
        public bool Request { get; set; }

        public List<string>? Scopes { get; set; }
        public string? Mode { get; set; }
        public int? DurationDays { get; set; }
        public List<ShareItemRef>? Items { get; set; }
        public string? Message { get; set; }
    }

    public sealed class DataSharePersonDto
    {
        public Guid UserId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Image { get; set; }

        /// <summary>ES: Equipos en común con el atleta o club (contexto).</summary>
        public string? Detail { get; set; }
    }

    public sealed class DataShareDto
    {
        public Guid Id { get; set; }
        public DataSharePersonDto Athlete { get; set; } = new();
        public DataSharePersonDto Recipient { get; set; } = new();
        public DataSharePersonDto? Owner { get; set; }
        public DataSharePersonDto RequestedBy { get; set; } = new();
        public string Initiator { get; set; } = string.Empty;
        public List<string> Scopes { get; set; } = new();
        public string Mode { get; set; } = DataShareRules.Period;
        public int? DurationDays { get; set; }
        public DateTime? ExpiresAt { get; set; }
        public int ItemsCount { get; set; }
        public string? Message { get; set; }

        /// <summary>ES: pending | approved | rejected | revoked | cancelled | expired.</summary>
        public string Status { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime? DecidedAt { get; set; }

        /// <summary>ES: Lo que puede hacer quien consulta.</summary>
        public bool CanDecide { get; set; }
        public bool CanRevoke { get; set; }
    }

    public sealed class MyDataSharesDto
    {
        /// <summary>ES: Atleta: solicitudes por aprobar.</summary>
        public List<DataShareDto> Pending { get; set; } = new();

        /// <summary>ES: Vigentes en las que participa (como atleta, quien comparte o quien recibe).</summary>
        public List<DataShareDto> Active { get; set; } = new();

        /// <summary>ES: Enviadas por quien consulta que esperan al atleta.</summary>
        public List<DataShareDto> Sent { get; set; } = new();

        /// <summary>ES: Rechazadas, quitadas o vencidas (las últimas 30).</summary>
        public List<DataShareDto> History { get; set; } = new();
    }

    public sealed class ShareEvaluationDto
    {
        public string Kind { get; set; } = string.Empty;
        public Guid Id { get; set; }
        public DateTime Date { get; set; }
        public string? TeamName { get; set; }
        public string? Description { get; set; }
        public int Throws { get; set; }
        public int Points { get; set; }

        /// <summary>ES: Puntos / máximo (5 por lanzamiento) en %.</summary>
        public double? Percent { get; set; }
    }

    public sealed class ShareThrowDto
    {
        public int Order { get; set; }
        public int? Box { get; set; }
        public double? Distance { get; set; }
        public double? Score { get; set; }
        public int? Deviation { get; set; }
        public string? Component { get; set; }
        public string? Diagonal { get; set; }
        public string? Observations { get; set; }
    }

    public sealed class ShareEvaluationDetailDto
    {
        public ShareEvaluationDto Summary { get; set; } = new();
        public List<ShareThrowDto> Throws { get; set; } = new();
    }

    public sealed class ShareWellnessDto
    {
        public DateTime Date { get; set; }
        public int Sleep { get; set; }
        public int Fatigue { get; set; }
        public int MusclePain { get; set; }
        public int Stress { get; set; }
        public int Mood { get; set; }
        public double AverageScore { get; set; }
        public string? ReadinessLevel { get; set; }
    }

    public sealed class ShareTrainingDto
    {
        public Guid Id { get; set; }
        public DateTime Date { get; set; }
        public string Status { get; set; } = string.Empty;
        public int Duration { get; set; }
        public int Throws { get; set; }
        public int DoneThrows { get; set; }
        public int? PlannedRpe { get; set; }
        public int? AthleteRpe { get; set; }
        public List<string> Blocks { get; set; } = new();
    }

    public sealed class ShareAchievementDto
    {
        public string Tournament { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        public string Level { get; set; } = string.Empty;
        public string Medal { get; set; } = string.Empty;
        public int? Position { get; set; }
        public string? Category { get; set; }
        public string? Modality { get; set; }
        public string? Location { get; set; }
    }

    public sealed class ShareProfileDto
    {
        public string? Category { get; set; }
        public string? Club { get; set; }
        public string? DominantHand { get; set; }
        public string? Country { get; set; }
        public DateTime? Seniority { get; set; }
    }

    /// <summary>ES: Lo que un entrenador puede ver de un atleta por los permisos vigentes.</summary>
    public sealed class SharedAthleteDto
    {
        public DataSharePersonDto Athlete { get; set; } = new();
        public List<string> Scopes { get; set; } = new();

        /// <summary>ES: Quién compartió (nombres) y vencimiento más lejano (null = sin vencer).</summary>
        public List<string> SharedBy { get; set; } = new();
        public DateTime? Until { get; set; }
        public bool OnlyItems { get; set; }

        public List<ShareEvaluationDto>? Evaluations { get; set; }
        public List<ShareWellnessDto>? Wellness { get; set; }
        public List<ShareTrainingDto>? Training { get; set; }
        public List<ShareAchievementDto>? Achievements { get; set; }
        public ShareProfileDto? Profile { get; set; }
    }

    public interface IDataShareService
    {
        Task<ResponseContract<List<DataSharePersonDto>>> CoachesForAsync(Guid me, Guid athleteId, string? search, CancellationToken ct = default);
        Task<ResponseContract<List<ShareEvaluationDto>>> ShareableEvaluationsAsync(Guid me, Guid athleteId, CancellationToken ct = default);
        Task<ResponseContract<DataShareDto>> CreateAsync(Guid me, CreateDataShareDto dto, CancellationToken ct = default);
        Task<ResponseContract<MyDataSharesDto>> MineAsync(Guid me, CancellationToken ct = default);
        Task<ResponseContract<DataShareDto>> DecideAsync(Guid me, Guid id, bool approve, CancellationToken ct = default);
        Task<ResponseContract<DataShareDto>> RevokeAsync(Guid me, Guid id, CancellationToken ct = default);
        Task<ResponseContract<List<SharedAthleteDto>>> SharedWithMeAsync(Guid me, CancellationToken ct = default);
        Task<ResponseContract<SharedAthleteDto>> SharedAthleteAsync(Guid me, Guid athleteId, CancellationToken ct = default);
        Task<ResponseContract<ShareEvaluationDetailDto>> SharedEvaluationAsync(Guid me, Guid athleteId, string kind, Guid id, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Compartir información de un atleta entre entrenadores con su aprobación. Todo lo que ve quien
    /// recibe sale de aquí y solo de los permisos vigentes; las evaluaciones solo traen los datos del atleta
    /// (aunque la evaluación sea de varios).
    /// </summary>
    public sealed class DataShareService(ApplicationDbContext context, INotifier notifier) : IDataShareService
    {
        public const int WellnessDays = 180;
        public const int TrainingDays = 180;
        public const string Target = "data-share";

        private Task<bool> IsCoachAsync(Guid userId, CancellationToken ct) =>
            context.UserRoles.AsNoTracking().AnyAsync(r => r.UserId == userId && r.RolId == RoleIds.Coach, ct);

        /// <summary>ES: Entrena al atleta (dueño o entrenador de un equipo activo en el que está).</summary>
        private Task<bool> CoachesAthleteAsync(Guid coachId, Guid athleteId, CancellationToken ct) =>
            context.TeamsUsers.AsNoTracking()
                .Where(m => m.UserId == athleteId && m.Status)
                .AnyAsync(m => context.Teams.Any(t => t.TeamId == m.TeamId && t.CoachId == coachId) ||
                               context.TeamsUsers.Any(c => c.TeamId == m.TeamId && c.UserId == coachId && c.Status &&
                                                           c.User!.UserRoles!.Any(ur => ur.RolId == RoleIds.Coach)), ct);

        private async Task<Dictionary<Guid, DataSharePersonDto>> PeopleAsync(IEnumerable<Guid> ids, CancellationToken ct)
        {
            var list = ids.Distinct().ToList();
            return await context.Users.AsNoTracking()
                .Where(u => list.Contains(u.UserId))
                .Select(u => new DataSharePersonDto
                {
                    UserId = u.UserId,
                    Name = (u.FirstName + " " + u.LastName).Trim(),
                    Image = u.Image,
                    Detail = u.Club,
                })
                .ToDictionaryAsync(u => u.UserId, ct);
        }

        private static DataSharePersonDto Person(Dictionary<Guid, DataSharePersonDto> people, Guid id) =>
            people.TryGetValue(id, out var p) ? p : new DataSharePersonDto { UserId = id, Name = "Usuario" };

        private DataShareDto Map(DataShare s, Guid me, Dictionary<Guid, DataSharePersonDto> people, DateTime now)
        {
            var status = DataShareRules.ShownStatus(s, now);
            return new DataShareDto
            {
                Id = s.DataShareId,
                Athlete = Person(people, s.AthleteId),
                Recipient = Person(people, s.RecipientCoachId),
                Owner = s.OwnerCoachId is { } o ? Person(people, o) : null,
                RequestedBy = Person(people, s.RequestedById),
                Initiator = s.Initiator,
                Scopes = DataShareRules.ParseScopes(s.Scopes),
                Mode = s.Mode,
                DurationDays = s.DurationDays,
                ExpiresAt = s.ExpiresAt,
                ItemsCount = s.Mode == DataShareRules.Items ? DataShareRules.ParseItems(s.ItemsJson).Count : 0,
                Message = s.Message,
                Status = status,
                CreatedAt = s.CreatedAt,
                DecidedAt = s.DecidedAt,
                CanDecide = status == DataShareRules.Pending && s.AthleteId == me,
                CanRevoke = (status == DataShareRules.Pending || status == DataShareRules.Approved) &&
                            (s.AthleteId == me || s.RecipientCoachId == me || s.RequestedById == me || s.OwnerCoachId == me),
            };
        }

        private async Task NotifyAsync(Guid to, Guid from, string title, string message, Guid shareId, CancellationToken ct)
        {
            if (to == from) return;
            try { await notifier.NotifyAsync(to, from, NotificationKinds.General, title, message, shareId, ct, Target); }
            catch { /* el permiso ya quedó guardado */ }
        }

        // ── Para el formulario ──

        public async Task<ResponseContract<List<DataSharePersonDto>>> CoachesForAsync(Guid me, Guid athleteId, string? search, CancellationToken ct = default)
        {
            var q = (search ?? string.Empty).Trim();
            if (q.Length >= 3)
            {
                // Cualquier entrenador de la app (siempre con aprobación del atleta).
                var like = q.ToLower();
                var found = await context.Users.AsNoTracking()
                    .Where(u => u.UserId != me && u.UserId != athleteId &&
                                u.UserRoles!.Any(r => r.RolId == RoleIds.Coach) &&
                                ((u.FirstName + " " + u.LastName).ToLower().Contains(like) || (u.Email ?? "").ToLower() == like))
                    .OrderBy(u => u.FirstName).ThenBy(u => u.LastName)
                    .Take(20)
                    .Select(u => new DataSharePersonDto { UserId = u.UserId, Name = (u.FirstName + " " + u.LastName).Trim(), Image = u.Image, Detail = u.Club })
                    .ToListAsync(ct);
                return ResponseContract<List<DataSharePersonDto>>.Ok(found);
            }

            // Entrenadores de los equipos del atleta, con el nombre del equipo.
            var teams = await context.TeamsUsers.AsNoTracking()
                .Where(m => m.UserId == athleteId && m.Status)
                .Select(m => new { m.TeamId, m.Team!.NameTeam, m.Team.CoachId })
                .ToListAsync(ct);
            var teamIds = teams.Select(t => t.TeamId).ToList();
            var assistants = await context.TeamsUsers.AsNoTracking()
                .Where(c => teamIds.Contains(c.TeamId) && c.Status && c.User!.UserRoles!.Any(r => r.RolId == RoleIds.Coach))
                .Select(c => new { c.TeamId, c.UserId })
                .ToListAsync(ct);
            var byCoach = new Dictionary<Guid, List<string>>();
            foreach (var t in teams) (byCoach.TryGetValue(t.CoachId, out var l) ? l : byCoach[t.CoachId] = new()).Add(t.NameTeam ?? "Equipo");
            foreach (var a in assistants)
            {
                var name = teams.First(t => t.TeamId == a.TeamId).NameTeam ?? "Equipo";
                var l = byCoach.TryGetValue(a.UserId, out var x) ? x : byCoach[a.UserId] = new();
                if (!l.Contains(name)) l.Add(name);
            }
            byCoach.Remove(me);
            byCoach.Remove(athleteId);
            var people = await PeopleAsync(byCoach.Keys, ct);
            var list = byCoach.Select(kv =>
            {
                var p = Person(people, kv.Key);
                return new DataSharePersonDto { UserId = p.UserId, Name = p.Name, Image = p.Image, Detail = string.Join(" · ", kv.Value) };
            }).OrderBy(p => p.Name).ToList();
            return ResponseContract<List<DataSharePersonDto>>.Ok(list);
        }

        public async Task<ResponseContract<List<ShareEvaluationDto>>> ShareableEvaluationsAsync(Guid me, Guid athleteId, CancellationToken ct = default)
        {
            if (me != athleteId && !await CoachesAthleteAsync(me, athleteId, ct))
                return ResponseContract<List<ShareEvaluationDto>>.Forbidden("Solo el atleta o sus entrenadores pueden elegir sus evaluaciones.");
            // El entrenador elige entre las de sus equipos; el atleta, entre todas las suyas.
            List<Guid>? teams = null;
            if (me != athleteId)
            {
                teams = await context.Teams.AsNoTracking().Where(t => t.CoachId == me).Select(t => t.TeamId)
                    .Concat(context.TeamsUsers.AsNoTracking().Where(c => c.UserId == me && c.Status).Select(c => c.TeamId))
                    .Distinct().ToListAsync(ct);
            }
            return ResponseContract<List<ShareEvaluationDto>>.Ok(await EvaluationsAsync(athleteId, teams, null, ct));
        }

        // ── Crear, decidir y quitar ──

        public async Task<ResponseContract<DataShareDto>> CreateAsync(Guid me, CreateDataShareDto dto, CancellationToken ct = default)
        {
            var error = DataShareRules.Validate(dto);
            if (error != null) return ResponseContract<DataShareDto>.Invalid(error);
            if (!await context.Users.AnyAsync(u => u.UserId == dto.AthleteId, ct))
                return ResponseContract<DataShareDto>.NotFound("El atleta no existe.");

            string initiator;
            Guid recipient;
            Guid? owner = null;
            if (me == dto.AthleteId)
            {
                initiator = DataShareRules.ByAthlete;
                if (dto.RecipientCoachId is not { } r || r == Guid.Empty) return ResponseContract<DataShareDto>.Invalid("Elige con qué entrenador compartir.");
                recipient = r;
            }
            else if (dto.Request)
            {
                initiator = DataShareRules.ByRecipient;
                recipient = me;
                if (!await IsCoachAsync(me, ct)) return ResponseContract<DataShareDto>.Forbidden("Solo un entrenador puede pedir información.");
            }
            else
            {
                initiator = DataShareRules.ByCoach;
                if (!await CoachesAthleteAsync(me, dto.AthleteId, ct))
                    return ResponseContract<DataShareDto>.Forbidden("Solo puedes compartir información de tus atletas.");
                if (dto.RecipientCoachId is not { } r || r == Guid.Empty) return ResponseContract<DataShareDto>.Invalid("Elige con qué entrenador compartir.");
                recipient = r;
                owner = me;
            }
            if (recipient == dto.AthleteId) return ResponseContract<DataShareDto>.Invalid("Elige a un entrenador.");
            if (initiator != DataShareRules.ByRecipient && recipient == me) return ResponseContract<DataShareDto>.Invalid("Elige a otro entrenador.");
            if (!await IsCoachAsync(recipient, ct)) return ResponseContract<DataShareDto>.Invalid("La persona elegida no es entrenador.");

            var mode = (dto.Mode ?? DataShareRules.Period).Trim().ToLowerInvariant();
            var scopes = mode == DataShareRules.Items
                ? new List<string> { DataShareRules.Evaluations }
                : DataShareRules.ParseScopes(string.Join(',', dto.Scopes ?? new List<string>()));
            string? itemsJson = null;
            if (mode == DataShareRules.Items)
            {
                if (initiator == DataShareRules.ByRecipient)
                    return ResponseContract<DataShareDto>.Invalid("Para pedir información elige un acceso por un tiempo.");
                // Solo evaluaciones del atleta (y, si comparte un entrenador, de sus equipos).
                var allowed = (await ShareableEvaluationsAsync(me, dto.AthleteId, ct)).Data ?? new();
                var items = dto.Items!
                    .Select(i => new ShareItemRef { Kind = i.Kind.Trim().ToLowerInvariant(), Id = i.Id })
                    .DistinctBy(i => (i.Kind, i.Id)).ToList();
                if (items.Any(i => !allowed.Any(a => a.Kind == i.Kind && a.Id == i.Id)))
                    return ResponseContract<DataShareDto>.Invalid("Una de las evaluaciones no es del atleta o no la puedes compartir.");
                itemsJson = JsonSerializer.Serialize(items, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            }

            var now = DateTime.UtcNow;
            var share = new DataShare
            {
                AthleteId = dto.AthleteId,
                RecipientCoachId = recipient,
                OwnerCoachId = owner,
                RequestedById = me,
                Initiator = initiator,
                Scopes = string.Join(',', scopes),
                Mode = mode,
                DurationDays = mode == DataShareRules.Items ? null : dto.DurationDays,
                ItemsJson = itemsJson,
                Message = string.IsNullOrWhiteSpace(dto.Message) ? null : dto.Message.Trim(),
                Status = DataShareRules.Pending,
                CreatedAt = now,
            };
            // Si lo comparte el propio atleta, ya está aprobado.
            if (initiator == DataShareRules.ByAthlete) Approve(share, now);
            context.DataShares.Add(share);
            await context.SaveChangesAsync(ct);

            var people = await PeopleAsync(new[] { share.AthleteId, share.RecipientCoachId, me }, ct);
            var athleteName = Person(people, share.AthleteId).Name;
            var meName = Person(people, me).Name;
            var what = mode == DataShareRules.Items
                ? $"{DataShareRules.ParseItems(itemsJson).Count} evaluaciones"
                : DataShareRules.ScopesLabel(scopes);
            if (initiator == DataShareRules.ByAthlete)
            {
                await NotifyAsync(recipient, me, "Te compartieron información",
                    $"{athleteName} compartió contigo: {what}. Lo ves en Compartido conmigo.", share.DataShareId, ct);
            }
            else
            {
                var body = initiator == DataShareRules.ByRecipient
                    ? $"{meName} pide ver tu información: {what}. Tú decides si lo apruebas."
                    : $"{meName} quiere compartir tu información ({what}) con {Person(people, recipient).Name}. Tú decides si lo apruebas.";
                await NotifyAsync(share.AthleteId, me, "Solicitud para compartir tu información", body, share.DataShareId, ct);
            }
            return ResponseContract<DataShareDto>.Ok(Map(share, me, await PeopleAsync(Ids(share), ct), now),
                initiator == DataShareRules.ByAthlete ? "Información compartida" : "Solicitud enviada al atleta");
        }

        private static IEnumerable<Guid> Ids(DataShare s)
        {
            yield return s.AthleteId;
            yield return s.RecipientCoachId;
            yield return s.RequestedById;
            if (s.OwnerCoachId is { } o) yield return o;
        }

        private static void Approve(DataShare s, DateTime now)
        {
            s.Status = DataShareRules.Approved;
            s.DecidedAt = now;
            s.ExpiresAt = s.DurationDays is { } d ? now.AddDays(d) : null;
        }

        public async Task<ResponseContract<DataShareDto>> DecideAsync(Guid me, Guid id, bool approve, CancellationToken ct = default)
        {
            var s = await context.DataShares.FirstOrDefaultAsync(x => x.DataShareId == id, ct);
            if (s == null) return ResponseContract<DataShareDto>.NotFound("La solicitud no existe.");
            if (s.AthleteId != me) return ResponseContract<DataShareDto>.Forbidden("Solo el atleta puede aprobar o rechazar.");
            if (s.Status != DataShareRules.Pending) return ResponseContract<DataShareDto>.Invalid("Esta solicitud ya fue respondida.");
            var now = DateTime.UtcNow;
            if (approve) Approve(s, now);
            else
            {
                s.Status = DataShareRules.Rejected;
                s.DecidedAt = now;
            }
            await context.SaveChangesAsync(ct);

            var people = await PeopleAsync(Ids(s), ct);
            var athlete = Person(people, s.AthleteId).Name;
            var what = s.Mode == DataShareRules.Items ? "las evaluaciones elegidas" : DataShareRules.ScopesLabel(DataShareRules.ParseScopes(s.Scopes));
            if (approve)
            {
                await NotifyAsync(s.RecipientCoachId, me, "Información compartida contigo",
                    $"{athlete} aprobó que veas {what}. Lo encuentras en Compartido conmigo.", s.DataShareId, ct);
                if (s.RequestedById != s.RecipientCoachId)
                    await NotifyAsync(s.RequestedById, me, "Solicitud aprobada", $"{athlete} aprobó compartir {what} con {Person(people, s.RecipientCoachId).Name}.", s.DataShareId, ct);
            }
            else
            {
                await NotifyAsync(s.RequestedById, me, "Solicitud rechazada", $"{athlete} no aprobó compartir {what}.", s.DataShareId, ct);
            }
            return ResponseContract<DataShareDto>.Ok(Map(s, me, people, now), approve ? "Aprobada" : "Rechazada");
        }

        public async Task<ResponseContract<DataShareDto>> RevokeAsync(Guid me, Guid id, CancellationToken ct = default)
        {
            var s = await context.DataShares.FirstOrDefaultAsync(x => x.DataShareId == id, ct);
            if (s == null) return ResponseContract<DataShareDto>.NotFound("El permiso no existe.");
            if (s.AthleteId != me && s.RecipientCoachId != me && s.RequestedById != me && s.OwnerCoachId != me)
                return ResponseContract<DataShareDto>.Forbidden("No participas en este permiso.");
            if (s.Status != DataShareRules.Pending && s.Status != DataShareRules.Approved)
                return ResponseContract<DataShareDto>.Invalid("Este permiso ya no está vigente.");
            var now = DateTime.UtcNow;
            var wasPending = s.Status == DataShareRules.Pending;
            s.Status = wasPending ? DataShareRules.Cancelled : DataShareRules.Revoked;
            s.RevokedAt = now;
            s.RevokedById = me;
            await context.SaveChangesAsync(ct);

            var people = await PeopleAsync(Ids(s), ct);
            if (!wasPending)
            {
                var meName = Person(people, me).Name;
                foreach (var to in Ids(s).Distinct().Where(x => x != me))
                    await NotifyAsync(to, me, "Acceso quitado", $"{meName} quitó el acceso compartido a la información de {Person(people, s.AthleteId).Name}.", s.DataShareId, ct);
            }
            return ResponseContract<DataShareDto>.Ok(Map(s, me, people, now), wasPending ? "Solicitud cancelada" : "Acceso quitado");
        }

        public async Task<ResponseContract<MyDataSharesDto>> MineAsync(Guid me, CancellationToken ct = default)
        {
            var rows = await context.DataShares.AsNoTracking()
                .Where(s => s.AthleteId == me || s.RecipientCoachId == me || s.RequestedById == me || s.OwnerCoachId == me)
                .OrderByDescending(s => s.CreatedAt)
                .Take(300)
                .ToListAsync(ct);
            var now = DateTime.UtcNow;
            var people = await PeopleAsync(rows.SelectMany(Ids), ct);
            var result = new MyDataSharesDto();
            foreach (var s in rows)
            {
                var dto = Map(s, me, people, now);
                if (dto.Status == DataShareRules.Pending)
                {
                    if (s.AthleteId == me) result.Pending.Add(dto);
                    else result.Sent.Add(dto);
                }
                else if (dto.Status == DataShareRules.Approved) result.Active.Add(dto);
                else if (result.History.Count < 30) result.History.Add(dto);
            }
            return ResponseContract<MyDataSharesDto>.Ok(result);
        }

        // ── Lo que ve quien recibe ──

        private async Task<List<DataShare>> ActiveForAsync(Guid me, Guid? athleteId, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            return await context.DataShares.AsNoTracking()
                .Where(s => s.RecipientCoachId == me && s.Status == DataShareRules.Approved && (s.ExpiresAt == null || s.ExpiresAt > now) &&
                            (athleteId == null || s.AthleteId == athleteId))
                .ToListAsync(ct);
        }

        /// <summary>ES: Alcance combinado de los permisos vigentes de un atleta.</summary>
        private static (HashSet<string> Scopes, bool AllEvaluations, HashSet<(string, Guid)> Items) Combine(IEnumerable<DataShare> shares)
        {
            var scopes = new HashSet<string>();
            var all = false;
            var items = new HashSet<(string, Guid)>();
            foreach (var s in shares)
            {
                if (s.Mode == DataShareRules.Items)
                {
                    scopes.Add(DataShareRules.Evaluations);
                    foreach (var i in DataShareRules.ParseItems(s.ItemsJson)) items.Add((i.Kind, i.Id));
                }
                else
                {
                    foreach (var sc in DataShareRules.ParseScopes(s.Scopes)) scopes.Add(sc);
                    if (s.Scopes.Contains(DataShareRules.Evaluations)) all = true;
                }
            }
            return (scopes, all, items);
        }

        public async Task<ResponseContract<List<SharedAthleteDto>>> SharedWithMeAsync(Guid me, CancellationToken ct = default)
        {
            var shares = await ActiveForAsync(me, null, ct);
            var people = await PeopleAsync(shares.SelectMany(Ids), ct);
            var list = shares.GroupBy(s => s.AthleteId).Select(g =>
            {
                var (scopes, all, _) = Combine(g);
                return new SharedAthleteDto
                {
                    Athlete = Person(people, g.Key),
                    Scopes = DataShareRules.AllScopes.Where(scopes.Contains).ToList(),
                    SharedBy = g.Select(s => s.OwnerCoachId is { } o ? Person(people, o).Name : Person(people, s.AthleteId).Name)
                        .Distinct().ToList(),
                    Until = g.Any(s => s.ExpiresAt == null) ? null : g.Max(s => s.ExpiresAt),
                    OnlyItems = scopes.SetEquals(new[] { DataShareRules.Evaluations }) && !all,
                };
            }).OrderBy(a => a.Athlete.Name).ToList();
            return ResponseContract<List<SharedAthleteDto>>.Ok(list);
        }

        public async Task<ResponseContract<SharedAthleteDto>> SharedAthleteAsync(Guid me, Guid athleteId, CancellationToken ct = default)
        {
            var shares = await ActiveForAsync(me, athleteId, ct);
            if (shares.Count == 0) return ResponseContract<SharedAthleteDto>.Forbidden("No tienes un permiso vigente para ver a este atleta.");
            var (scopes, all, items) = Combine(shares);
            var people = await PeopleAsync(shares.SelectMany(Ids), ct);
            var result = new SharedAthleteDto
            {
                Athlete = Person(people, athleteId),
                Scopes = DataShareRules.AllScopes.Where(scopes.Contains).ToList(),
                SharedBy = shares.Select(s => s.OwnerCoachId is { } o ? Person(people, o).Name : Person(people, s.AthleteId).Name).Distinct().ToList(),
                Until = shares.Any(s => s.ExpiresAt == null) ? null : shares.Max(s => s.ExpiresAt),
                OnlyItems = !all,
            };
            if (scopes.Contains(DataShareRules.Evaluations))
                result.Evaluations = await EvaluationsAsync(athleteId, null, all ? null : items, ct);
            if (scopes.Contains(DataShareRules.Wellness))
            {
                var from = DateTime.UtcNow.Date.AddDays(-WellnessDays);
                result.Wellness = await context.DailyWellnessAssessments.AsNoTracking()
                    .Where(w => w.AthleteId == athleteId && w.ScaleVersion == DailyWellness.McLeanScaleVersion && w.AssessmentDate >= from)
                    .OrderByDescending(w => w.AssessmentDate)
                    .Select(w => new ShareWellnessDto
                    {
                        Date = w.AssessmentDate,
                        Sleep = w.Sleep,
                        Fatigue = w.Fatigue,
                        MusclePain = w.MusclePain,
                        Stress = w.Stress,
                        Mood = w.Mood,
                        AverageScore = w.AverageScore,
                        ReadinessLevel = w.ReadinessLevel,
                    })
                    .ToListAsync(ct);
            }
            if (scopes.Contains(DataShareRules.Training))
                result.Training = await TrainingAsync(athleteId, ct);
            if (scopes.Contains(DataShareRules.Achievements))
            {
                result.Achievements = await context.AthleteAchievements.AsNoTracking()
                    .Where(a => a.AthleteId == athleteId)
                    .OrderByDescending(a => a.EventDate)
                    .Select(a => new ShareAchievementDto
                    {
                        Tournament = a.Tournament,
                        Date = a.EventDate,
                        Level = a.Level,
                        Medal = a.Medal,
                        Position = a.Position,
                        Category = a.Category,
                        Modality = a.Modality,
                        Location = a.Location,
                    })
                    .ToListAsync(ct);
                result.Profile = await context.Users.AsNoTracking()
                    .Where(u => u.UserId == athleteId)
                    .Select(u => new ShareProfileDto
                    {
                        Category = u.Category,
                        Club = u.Club,
                        DominantHand = u.DominantHand,
                        Country = u.Country,
                        Seniority = u.Seniority,
                    })
                    .FirstOrDefaultAsync(ct);
            }
            return ResponseContract<SharedAthleteDto>.Ok(result);
        }

        public async Task<ResponseContract<ShareEvaluationDetailDto>> SharedEvaluationAsync(Guid me, Guid athleteId, string kind, Guid id, CancellationToken ct = default)
        {
            kind = (kind ?? string.Empty).Trim().ToLowerInvariant();
            var shares = await ActiveForAsync(me, athleteId, ct);
            var (scopes, all, items) = Combine(shares);
            if (!scopes.Contains(DataShareRules.Evaluations) || (!all && !items.Contains((kind, id))))
                return ResponseContract<ShareEvaluationDetailDto>.Forbidden("No tienes un permiso vigente para ver esta evaluación.");
            var summary = (await EvaluationsAsync(athleteId, null, new HashSet<(string, Guid)> { (kind, id) }, ct)).FirstOrDefault();
            if (summary == null) return ResponseContract<ShareEvaluationDetailDto>.NotFound("La evaluación no existe.");

            // Solo los lanzamientos de este atleta.
            List<ShareThrowDto> throws = kind switch
            {
                "strength" => await context.EvaluationDetailStrengths.AsNoTracking()
                    .Where(d => d.AssessStrengthId == id && d.AthleteId == athleteId && d.Status)
                    .OrderBy(d => d.ThrowOrder)
                    .Select(d => new ShareThrowDto
                    {
                        Order = d.ThrowOrder, Box = d.BoxNumber, Distance = (double?)d.TargetDistance,
                        Score = (double?)d.ScoreObtained, Deviation = d.Deviation, Observations = d.Observations,
                    }).ToListAsync(ct),
                "direction" => await context.EvaluationDetailDirections.AsNoTracking()
                    .Where(d => d.AssessDirectionId == id && d.AthleteId == athleteId && d.Status)
                    .OrderBy(d => d.ThrowOrder)
                    .Select(d => new ShareThrowDto
                    {
                        Order = d.ThrowOrder, Box = d.BoxNumber, Distance = (double?)d.TargetDistance,
                        Score = (double?)d.ScoreObtained, Observations = d.Observations,
                    }).ToListAsync(ct),
                _ => await context.SaremasThrows.AsNoTracking()
                    .Where(t => t.SaremasEvalId == id && t.AthleteId == athleteId && t.Status)
                    .OrderBy(t => t.ThrowNumber)
                    .Select(t => new ShareThrowDto
                    {
                        Order = t.ThrowNumber, Score = t.ScoreObtained, Component = t.TechnicalComponent,
                        Diagonal = t.Diagonal, Observations = t.Observations,
                    }).ToListAsync(ct),
            };
            return ResponseContract<ShareEvaluationDetailDto>.Ok(new ShareEvaluationDetailDto { Summary = summary, Throws = throws });
        }

        /// <summary>
        /// ES: Evaluaciones del atleta (solo sus lanzamientos). <paramref name="teams"/> limita a esos equipos;
        /// <paramref name="only"/> a evaluaciones concretas.
        /// </summary>
        private async Task<List<ShareEvaluationDto>> EvaluationsAsync(Guid athleteId, List<Guid>? teams,
            HashSet<(string, Guid)>? only, CancellationToken ct)
        {
            // Filas planas (solo del atleta) y se agrupan en memoria.
            var strength = await context.EvaluationDetailStrengths.AsNoTracking()
                .Where(d => d.AthleteId == athleteId && d.Status && (teams == null || teams.Contains(d.AssessStrength.TeamId)))
                .Select(d => new EvalRow("strength", d.AssessStrengthId, d.AssessStrength.EvaluationDate, d.AssessStrength.Description,
                    d.AssessStrength.Team!.NameTeam, (double)(d.ScoreObtained ?? 0)))
                .ToListAsync(ct);
            var direction = await context.EvaluationDetailDirections.AsNoTracking()
                .Where(d => d.AthleteId == athleteId && d.Status && (teams == null || teams.Contains(d.AssessDirection.TeamId)))
                .Select(d => new EvalRow("direction", d.AssessDirectionId, d.AssessDirection.EvaluationDate, d.AssessDirection.Description,
                    d.AssessDirection.Team!.NameTeam, (double)(d.ScoreObtained ?? 0)))
                .ToListAsync(ct);
            var saremas = await context.SaremasThrows.AsNoTracking()
                .Where(t => t.AthleteId == athleteId && t.Status && (teams == null || teams.Contains(t.SaremasEvaluation!.TeamId)))
                .Select(t => new EvalRow("saremas", t.SaremasEvalId, t.SaremasEvaluation!.EvaluationDate, t.SaremasEvaluation.Description,
                    t.SaremasEvaluation.Team!.NameTeam, t.ScoreObtained))
                .ToListAsync(ct);

            var list = strength.Concat(direction).Concat(saremas)
                .Where(r => only == null || only.Contains((r.Kind, r.Id)))
                .GroupBy(r => (r.Kind, r.Id))
                .Select(g => new ShareEvaluationDto
                {
                    Kind = g.Key.Kind,
                    Id = g.Key.Id,
                    Date = g.First().Date,
                    Description = g.First().Description,
                    TeamName = g.First().Team,
                    Throws = g.Count(),
                    Points = (int)Math.Round(g.Sum(r => r.Score)),
                })
                .OrderByDescending(e => e.Date)
                .ToList();
            foreach (var e in list) e.Percent = e.Throws == 0 ? null : Math.Round(e.Points * 100.0 / (e.Throws * 5), 1);
            return list;
        }

        private sealed record EvalRow(string Kind, Guid Id, DateTime Date, string? Description, string? Team, double Score);

        private async Task<List<ShareTrainingDto>> TrainingAsync(Guid athleteId, CancellationToken ct)
        {
            var from = DateTime.UtcNow.Date.AddDays(-TrainingDays);
            var rows = await context.TrainingSessions.AsNoTracking()
                .Where(s => s.Microcycle!.Macrocycle!.AthleteId == athleteId && s.Microcycle.EndDate >= from)
                .Select(s => new
                {
                    s.TrainingSessionId,
                    s.Microcycle!.StartDate,
                    s.DayOfWeek,
                    s.Status,
                    s.Duration,
                    s.PlannedRpe,
                    s.AthleteRpe,
                    Parts = s.Parts.OrderBy(p => p.Order).Select(p => new
                    {
                        p.Name,
                        Throws = p.Sections.Sum(x => (int?)x.NumberOfThrows) ?? 0,
                        Done = p.Sections.Where(x => x.EndTime != null || x.Status == "terminada" || x.Status == "finalizada" || x.Status == "completada")
                            .Sum(x => (int?)x.NumberOfThrows) ?? 0,
                    }).ToList(),
                })
                .ToListAsync(ct);
            return rows
                .Select(r => new ShareTrainingDto
                {
                    Id = r.TrainingSessionId,
                    Date = BocciaCoaching.Services.Training.SessionScheduleService.SessionDate(r.StartDate, r.DayOfWeek),
                    Status = r.Status,
                    Duration = r.Duration,
                    PlannedRpe = r.PlannedRpe,
                    AthleteRpe = r.AthleteRpe,
                    Throws = r.Parts.Sum(p => p.Throws),
                    DoneThrows = r.Parts.Sum(p => p.Done),
                    Blocks = r.Parts.Select(p => p.Name).ToList(),
                })
                .Where(r => r.Date >= from && r.Date <= DateTime.UtcNow.Date.AddDays(1))
                .OrderByDescending(r => r.Date)
                .ToList();
        }
    }
}
