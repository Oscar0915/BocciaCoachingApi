using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.I18n;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Competitions
{
    /// <summary>
    /// ES: Competencias (torneos): el entrenador las crea para sus atletas y la entidad para su gente.
    /// Convocar es informativo (notificación con push); registrar resultados marca la competencia como
    /// realizada y crea la entrada del palmarés de cada atleta.
    /// </summary>
    public sealed class SaveCompetitionDto
    {
        public string Name { get; set; } = string.Empty;
        public string Level { get; set; } = "local";
        public string? Category { get; set; }
        public string? Modality { get; set; }
        public string? Location { get; set; }

        /// <summary>ES: Sede del catálogo de división política (municipio, departamento o país).</summary>
        public string? PlaceCode { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public string? Notes { get; set; }

        /// <summary>ES: Solo al crear: la entidad dueña (null = del entrenador).</summary>
        public Guid? OrganizationId { get; set; }
    }

    public sealed class ConvokeAthletesDto
    {
        public List<Guid> AthleteIds { get; set; } = new();
    }

    public sealed class CompetitionResultDto
    {
        public Guid AthleteId { get; set; }

        /// <summary>ES: oro | plata | bronce | participacion</summary>
        public string Medal { get; set; } = "participacion";

        public int? Position { get; set; }
    }

    public sealed class SaveCompetitionResultsDto
    {
        public List<CompetitionResultDto> Results { get; set; } = new();
    }

    public sealed class CompetitionAthleteItemDto
    {
        public Guid AthleteId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Medal { get; set; }
        public int? Position { get; set; }
    }

    public sealed class CompetitionDto
    {
        public Guid CompetitionId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Level { get; set; } = "local";
        public string? Category { get; set; }
        public string? Modality { get; set; }
        public string? Location { get; set; }
        public string? PlaceCode { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public string? Notes { get; set; }
        public string Status { get; set; } = "scheduled";
        public Guid? OrganizationId { get; set; }

        /// <summary>ES: Hay cambios en los participantes sin pasar al palmarés.</summary>
        public bool ResultsPending { get; set; }
        public List<CompetitionAthleteItemDto> Athletes { get; set; } = new();

        /// <summary>ES: Convocados que aún no tienen cuenta (solo para quien gestiona).</summary>
        public List<CompetitionGuestDto> Guests { get; set; } = new();

        /// <summary>ES: Posibles cuentas por revisar (solo para quien gestiona).</summary>
        public int PendingMatches { get; set; }
    }

    /// <summary>ES: Lo que ve el atleta: la competencia a la que lo convocaron y su resultado.</summary>
    public sealed class MyCompetitionDto
    {
        public Guid CompetitionId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Level { get; set; } = "local";
        public string? Location { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public string Status { get; set; } = "scheduled";

        /// <summary>ES: Quién convoca: el nombre del entrenador o de la entidad.</summary>
        public string ByName { get; set; } = string.Empty;

        public string? Medal { get; set; }
        public int? Position { get; set; }
    }

    public partial interface ICompetitionService
    {
        Task<ResponseContract<List<CompetitionDto>>> ListAsync(Guid userId, Guid? orgId, CancellationToken ct = default);
        Task<ResponseContract<CompetitionDto>> SaveAsync(Guid userId, Guid? competitionId, SaveCompetitionDto dto, CancellationToken ct = default);
        Task<ResponseContract<CompetitionDto>> CancelAsync(Guid userId, Guid competitionId, CancellationToken ct = default);
        Task<ResponseContract<CompetitionDto>> ConvokeAsync(Guid userId, Guid competitionId, ConvokeAthletesDto dto, CancellationToken ct = default);
        Task<ResponseContract<CompetitionDto>> RemoveAthleteAsync(Guid userId, Guid competitionId, Guid athleteId, CancellationToken ct = default);
        Task<ResponseContract<CompetitionDto>> SaveResultsAsync(Guid userId, Guid competitionId, SaveCompetitionResultsDto dto, CancellationToken ct = default);
        Task<ResponseContract<List<MyCompetitionDto>>> MineAsync(Guid athleteId, CancellationToken ct = default);
        Task<ResponseContract<List<CompetitionDto>>> AthleteConvocationsAsync(Guid userId, Guid athleteId, DateTime? from, DateTime? to, CancellationToken ct = default);
    }

    public sealed partial class CompetitionService(ApplicationDbContext context, INotifier notifier) : ICompetitionService
    {
        public static readonly string[] Levels = { "local", "regional", "nacional", "internacional" };
        public static readonly string[] Medals = { "oro", "plata", "bronce", "participacion" };

        /// <summary>ES: Clasificaciones de boccia; una competencia puede ser de una, de varias o de todas.</summary>
        public static readonly string[] Classes = { "BC1", "BC2", "BC3", "BC4" };

        /// <summary>
        /// ES: Lleva las categorías a una lista ordenada y sin repetir ("BC1,BC3"); "todas" son las cuatro.
        /// Texto que no son clasificaciones (registros anteriores escritos a mano) se guarda tal cual.
        /// </summary>
        public static string? NormalizeCategories(string? raw)
        {
            var v = raw?.Trim();
            if (string.IsNullOrEmpty(v)) return null;
            if (v.Equals("todas", StringComparison.OrdinalIgnoreCase) || v.Equals("all", StringComparison.OrdinalIgnoreCase))
                return string.Join(",", Classes);
            var parts = v.Split(new[] { ',', ';', '/', '·', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(x => x.ToUpperInvariant()).ToList();
            if (parts.Count == 0 || parts.Any(x => !Classes.Contains(x))) return Clip(v, 20);
            return string.Join(",", Classes.Where(parts.Contains));
        }

        /// <summary>ES: Categorías de la competencia como lista (vacía si no se indicó o es texto libre).</summary>
        public static List<string> CategoryList(string? category) =>
            (category ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(Classes.Contains).ToList();

        /// <summary>ES: Pantalla de la app a la que lleva la notificación.</summary>
        public const string Target = "competitions";

        private const string NoAccess = "No puedes gestionar esta competencia.";

        public async Task<ResponseContract<List<CompetitionDto>>> ListAsync(Guid userId, Guid? orgId, CancellationToken ct = default)
        {
            if (orgId is { } org && !await AdministersOrgAsync(userId, org, ct))
                return ResponseContract<List<CompetitionDto>>.Forbidden("Solo el administrador de la entidad ve sus competencias.");

            var query = context.Competitions.AsNoTracking();
            query = orgId is { } o
                ? query.Where(c => c.OrganizationId == o)
                : query.Where(c => c.OrganizationId == null && c.CreatedById == userId);
            var rows = await query.OrderByDescending(c => c.StartDate).Take(200).ToListAsync(ct);
            var items = new List<CompetitionDto>();
            foreach (var c in rows) items.Add(await ToDtoAsync(c, ct));
            return ResponseContract<List<CompetitionDto>>.Ok(items);
        }

        public async Task<ResponseContract<CompetitionDto>> SaveAsync(Guid userId, Guid? competitionId, SaveCompetitionDto dto, CancellationToken ct = default)
        {
            var name = (dto.Name ?? string.Empty).Trim();
            if (name.Length is < 3 or > 200) return ResponseContract<CompetitionDto>.Invalid("El nombre debe tener entre 3 y 200 caracteres.");
            var level = (dto.Level ?? "").Trim().ToLowerInvariant();
            if (!Levels.Contains(level)) return ResponseContract<CompetitionDto>.Invalid("Nivel no válido (local, regional, nacional o internacional).");
            if (dto.StartDate == default) return ResponseContract<CompetitionDto>.Invalid("Falta la fecha de la competencia.");
            if (dto.EndDate is { } end && end.Date < dto.StartDate.Date)
                return ResponseContract<CompetitionDto>.Invalid("La fecha final no puede ser antes de la inicial.");

            Competition c;
            if (competitionId is { } id)
            {
                var found = await context.Competitions.FirstOrDefaultAsync(x => x.CompetitionId == id, ct);
                if (found == null) return ResponseContract<CompetitionDto>.NotFound("No existe esa competencia.");
                if (!await ManagesAsync(userId, found, ct)) return ResponseContract<CompetitionDto>.Forbidden(NoAccess);
                if (found.Status == "done") return ResponseContract<CompetitionDto>.Invalid("Ya tiene resultados registrados; no se puede editar.");
                c = found;
                c.UpdatedAt = DateTime.UtcNow;
            }
            else
            {
                if (dto.OrganizationId is { } org && !await AdministersOrgAsync(userId, org, ct))
                    return ResponseContract<CompetitionDto>.Forbidden("Solo el administrador de la entidad crea sus competencias.");
                c = new Competition
                {
                    CreatedById = userId,
                    OrganizationId = dto.OrganizationId,
                    CreatedAt = DateTime.UtcNow,
                };
                context.Competitions.Add(c);
            }

            c.Name = name;
            c.Level = level;
            c.Category = NormalizeCategories(dto.Category);
            c.Modality = Clip(dto.Modality, 20);
            // La sede sale del catálogo; el texto queda para mostrarla (o es el escrito antes a mano).
            c.PlaceCode = BocciaCoaching.Services.Geo.GeoCatalog.CleanCode(dto.PlaceCode);
            c.Location = Clip(dto.Location, 150) ?? Clip(BocciaCoaching.Services.Geo.GeoCatalog.DisplayOf(c.PlaceCode), 150);
            c.StartDate = dto.StartDate.Date;
            c.EndDate = dto.EndDate?.Date;
            c.Notes = Clip(dto.Notes, 1000);
            await context.SaveChangesAsync(ct);
            return ResponseContract<CompetitionDto>.Ok(await ToDtoAsync(c, ct), "Competencia guardada");
        }

        public async Task<ResponseContract<CompetitionDto>> CancelAsync(Guid userId, Guid competitionId, CancellationToken ct = default)
        {
            var c = await context.Competitions.FirstOrDefaultAsync(x => x.CompetitionId == competitionId, ct);
            if (c == null) return ResponseContract<CompetitionDto>.NotFound("No existe esa competencia.");
            if (!await ManagesAsync(userId, c, ct)) return ResponseContract<CompetitionDto>.Forbidden(NoAccess);
            if (c.Status == "done") return ResponseContract<CompetitionDto>.Invalid("Ya tiene resultados registrados; no se puede cancelar.");
            if (c.Status != "cancelled")
            {
                c.Status = "cancelled";
                c.UpdatedAt = DateTime.UtcNow;
                var convoked = await context.CompetitionAthletes.AsNoTracking()
                    .Where(a => a.CompetitionId == c.CompetitionId).Select(a => a.AthleteId).ToListAsync(ct);
                var languages = await LanguagesAsync(convoked, ct);
                foreach (var athleteId in convoked)
                {
                    var lang = languages.GetValueOrDefault(athleteId, "es");
                    await notifier.NotifyAsync(athleteId, userId, NotificationKinds.General,
                        ServerTexts.CompetitionCancelledTitle(lang),
                        ServerTexts.CompetitionCancelledBody(lang, c.Name, c.StartDate),
                        c.CompetitionId, ct, Target);
                }
                await context.SaveChangesAsync(ct);
            }
            return ResponseContract<CompetitionDto>.Ok(await ToDtoAsync(c, ct), "Competencia cancelada");
        }

        public async Task<ResponseContract<CompetitionDto>> ConvokeAsync(Guid userId, Guid competitionId, ConvokeAthletesDto dto, CancellationToken ct = default)
        {
            var c = await context.Competitions.FirstOrDefaultAsync(x => x.CompetitionId == competitionId, ct);
            if (c == null) return ResponseContract<CompetitionDto>.NotFound("No existe esa competencia.");
            if (!await ManagesAsync(userId, c, ct)) return ResponseContract<CompetitionDto>.Forbidden(NoAccess);
            if (c.Status != "scheduled") return ResponseContract<CompetitionDto>.Invalid("Solo se convoca a competencias programadas.");
            var wanted = (dto.AthleteIds ?? new()).Distinct().ToList();
            if (wanted.Count == 0) return ResponseContract<CompetitionDto>.Invalid("Elige al menos un atleta.");

            var mine = await ManagedAthleteIdsAsync(userId, c, ct);
            var outsiders = wanted.Where(a => !mine.Contains(a)).ToList();
            if (outsiders.Count > 0) return ResponseContract<CompetitionDto>.Invalid("Solo puedes convocar a tus propios atletas.");

            var already = await context.CompetitionAthletes
                .Where(a => a.CompetitionId == c.CompetitionId).Select(a => a.AthleteId).ToListAsync(ct);
            var added = wanted.Except(already).ToList();
            var byName = await ByNameAsync(c, ct);
            var languages = await LanguagesAsync(added, ct);
            foreach (var athleteId in added)
            {
                context.CompetitionAthletes.Add(new CompetitionAthlete
                {
                    CompetitionId = c.CompetitionId,
                    AthleteId = athleteId,
                    CreatedAt = DateTime.UtcNow,
                });
                var lang = languages.GetValueOrDefault(athleteId, "es");
                await notifier.NotifyAsync(athleteId, userId, NotificationKinds.General,
                    ServerTexts.ConvocationTitle(lang, c.Name),
                    ServerTexts.ConvocationBody(lang, byName, c.Name, c.StartDate, c.Location),
                    c.CompetitionId, ct, Target);
            }
            if (added.Count > 0) await context.SaveChangesAsync(ct);
            return ResponseContract<CompetitionDto>.Ok(await ToDtoAsync(c, ct),
                added.Count == 0 ? "Ya estaban convocados" : $"{added.Count} {(added.Count == 1 ? "atleta convocado" : "atletas convocados")}");
        }

        public async Task<ResponseContract<CompetitionDto>> RemoveAthleteAsync(Guid userId, Guid competitionId, Guid athleteId, CancellationToken ct = default)
        {
            var c = await context.Competitions.FirstOrDefaultAsync(x => x.CompetitionId == competitionId, ct);
            if (c == null) return ResponseContract<CompetitionDto>.NotFound("No existe esa competencia.");
            if (!await ManagesAsync(userId, c, ct)) return ResponseContract<CompetitionDto>.Forbidden(NoAccess);
            var row = await context.CompetitionAthletes.FirstOrDefaultAsync(a => a.CompetitionId == competitionId && a.AthleteId == athleteId, ct);
            if (row == null) return ResponseContract<CompetitionDto>.NotFound("Ese atleta no está convocado.");
            if (row.AchievementId != null) return ResponseContract<CompetitionDto>.Invalid("Ya tiene resultado registrado; no se puede quitar.");
            context.CompetitionAthletes.Remove(row);
            await context.SaveChangesAsync(ct);
            return ResponseContract<CompetitionDto>.Ok(await ToDtoAsync(c, ct), "Atleta quitado de la convocatoria");
        }

        public async Task<ResponseContract<CompetitionDto>> SaveResultsAsync(Guid userId, Guid competitionId, SaveCompetitionResultsDto dto, CancellationToken ct = default)
        {
            var c = await context.Competitions.FirstOrDefaultAsync(x => x.CompetitionId == competitionId, ct);
            if (c == null) return ResponseContract<CompetitionDto>.NotFound("No existe esa competencia.");
            if (!await ManagesAsync(userId, c, ct)) return ResponseContract<CompetitionDto>.Forbidden(NoAccess);
            if (c.Status == "cancelled") return ResponseContract<CompetitionDto>.Invalid("La competencia está cancelada.");
            if (await context.CompetitionEntries.AnyAsync(e => e.CompetitionId == c.CompetitionId, ct))
                return ResponseContract<CompetitionDto>.Invalid("Esta competencia ya tiene participantes por categoría. Actualiza la app para corregir los resultados.");
            var results = dto.Results ?? new();
            if (results.Count == 0) return ResponseContract<CompetitionDto>.Invalid("Registra al menos un resultado.");
            if (results.Any(r => !Medals.Contains((r.Medal ?? "").Trim().ToLowerInvariant())))
                return ResponseContract<CompetitionDto>.Invalid("Resultado no válido (oro, plata, bronce o participacion).");

            var rows = await context.CompetitionAthletes
                .Where(a => a.CompetitionId == c.CompetitionId).ToListAsync(ct);
            var byAthlete = rows.ToDictionary(r => r.AthleteId);
            if (results.Any(r => !byAthlete.ContainsKey(r.AthleteId)))
                return ResponseContract<CompetitionDto>.Invalid("Solo se registran resultados de los atletas convocados.");

            var coachId = c.OrganizationId == null ? c.CreatedById : (Guid?)null;
            var compCategories = CategoryList(c.Category);
            var resultIds = results.Select(r => r.AthleteId).ToList();
            var athleteCategories = await context.Users.AsNoTracking()
                .Where(u => resultIds.Contains(u.UserId))
                .Select(u => new { u.UserId, u.Category })
                .ToDictionaryAsync(u => u.UserId, u => u.Category, ct);
            var byName = await ByNameAsync(c, ct);
            var languages = await LanguagesAsync(results.Select(r => r.AthleteId).ToList(), ct);
            foreach (var r in results)
            {
                var row = byAthlete[r.AthleteId];
                var medal = (r.Medal ?? "participacion").Trim().ToLowerInvariant();
                row.Medal = medal;
                row.Position = r.Position;

                // El palmarés del atleta: crea la entrada o actualiza la ya creada por esta competencia.
                AthleteAchievement? achievement = row.AchievementId == null
                    ? null
                    : await context.AthleteAchievements.FirstOrDefaultAsync(a => a.AthleteAchievementId == row.AchievementId, ct);
                if (achievement == null)
                {
                    achievement = new AthleteAchievement
                    {
                        AthleteId = r.AthleteId,
                        CreatedAt = DateTime.UtcNow,
                    };
                    context.AthleteAchievements.Add(achievement);
                    row.AchievementId = achievement.AthleteAchievementId;
                }
                achievement.Tournament = c.Name;
                achievement.EventDate = c.StartDate;
                achievement.Level = c.Level;
                achievement.Location = c.Location;
                achievement.Category = CategoryFor(c.Category, compCategories, athleteCategories.GetValueOrDefault(r.AthleteId));
                achievement.Modality = c.Modality;
                achievement.Medal = medal;
                achievement.Position = r.Position;
                achievement.CoachId = coachId;
                achievement.TeamName = c.OrganizationId == null ? achievement.TeamName : byName;
                achievement.UpdatedAt = DateTime.UtcNow;

                var lang = languages.GetValueOrDefault(r.AthleteId, "es");
                await notifier.NotifyAsync(r.AthleteId, userId, NotificationKinds.General,
                    ServerTexts.ResultTitle(lang, c.Name),
                    ServerTexts.ResultBody(lang, c.Name, ServerTexts.ResultWhat(lang, medal, r.Position)),
                    c.CompetitionId, ct, Target);
            }
            c.Status = "done";
            c.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            return ResponseContract<CompetitionDto>.Ok(await ToDtoAsync(c, ct),
                $"{results.Count} {(results.Count == 1 ? "resultado registrado" : "resultados registrados")} en el palmarés");
        }

        public async Task<ResponseContract<List<MyCompetitionDto>>> MineAsync(Guid athleteId, CancellationToken ct = default)
        {
            var rows = await context.CompetitionAthletes.AsNoTracking()
                .Where(a => a.AthleteId == athleteId)
                .Join(context.Competitions.AsNoTracking(), a => a.CompetitionId, c => c.CompetitionId,
                    (a, c) => new { a, c })
                .OrderByDescending(x => x.c.StartDate)
                .Take(100)
                .ToListAsync(ct);
            var items = new List<MyCompetitionDto>();
            foreach (var x in rows)
                items.Add(new MyCompetitionDto
                {
                    CompetitionId = x.c.CompetitionId,
                    Name = x.c.Name,
                    Level = x.c.Level,
                    Location = x.c.Location,
                    StartDate = DateTime.SpecifyKind(x.c.StartDate, DateTimeKind.Utc),
                    EndDate = x.c.EndDate is { } e ? DateTime.SpecifyKind(e, DateTimeKind.Utc) : null,
                    Status = x.c.Status,
                    ByName = await ByNameAsync(x.c, ct),
                    Medal = x.a.Medal,
                    Position = x.a.Position,
                });
            return ResponseContract<List<MyCompetitionDto>>.Ok(items);
        }

        /// <summary>
        /// ES: Competencias programadas a las que está convocado el atleta (de su entrenador o de su
        /// entidad), para llevarlas como eventos al crear su macrociclo. Las ve quien lo entrena o
        /// administra su entidad.
        /// </summary>
        public async Task<ResponseContract<List<CompetitionDto>>> AthleteConvocationsAsync(Guid userId, Guid athleteId, DateTime? from, DateTime? to, CancellationToken ct = default)
        {
            if (!await CanSeeAthleteAsync(userId, athleteId, ct))
                return ResponseContract<List<CompetitionDto>>.Forbidden("Solo quien entrena al atleta ve sus convocatorias.");
            var ids = context.CompetitionAthletes.AsNoTracking().Where(a => a.AthleteId == athleteId).Select(a => a.CompetitionId);
            var query = context.Competitions.AsNoTracking().Where(c => ids.Contains(c.CompetitionId) && c.Status == "scheduled");
            if (from is { } f) query = query.Where(c => (c.EndDate ?? c.StartDate) >= f.Date);
            if (to is { } t) query = query.Where(c => c.StartDate <= t.Date);
            var rows = await query.OrderBy(c => c.StartDate).Take(100).ToListAsync(ct);
            var items = new List<CompetitionDto>();
            foreach (var c in rows) items.Add(await ToDtoAsync(c, ct));
            return ResponseContract<List<CompetitionDto>>.Ok(items);
        }

        // ── Permisos y ayudas ─────────────────────────────────────────

        /// <summary>ES: Categoría del palmarés: la del atleta si la competencia la incluye; si es de una sola, esa.</summary>
        private static string? CategoryFor(string? raw, List<string> compCategories, string? athleteCategory)
        {
            if (compCategories.Count == 0) return raw;
            var own = athleteCategory?.Trim().ToUpperInvariant();
            if (own != null && compCategories.Contains(own)) return own;
            return compCategories.Count == 1 ? compCategories[0] : null;
        }

        /// <summary>ES: Lo entrena (dueño o entrenador de un equipo activo suyo), administra su entidad, o es Admin.</summary>
        private async Task<bool> CanSeeAthleteAsync(Guid userId, Guid athleteId, CancellationToken ct)
        {
            if (userId == athleteId) return true;
            if (await context.TeamsUsers.AsNoTracking()
                    .Where(m => m.UserId == athleteId && m.Status)
                    .AnyAsync(m => context.Teams.Any(t => t.TeamId == m.TeamId && t.CoachId == userId) ||
                                   context.TeamsUsers.Any(x => x.TeamId == m.TeamId && x.UserId == userId && x.Status &&
                                                               x.User!.UserRoles!.Any(ur => ur.RolId == RoleIds.Coach)), ct))
                return true;
            var orgs = context.OrganizationMembers.AsNoTracking()
                .Where(m => m.UserId == athleteId && m.Role == "athlete" && m.Status == "active")
                .Select(m => m.OrganizationId);
            if (await context.OrganizationMembers.AsNoTracking().AnyAsync(m =>
                    orgs.Contains(m.OrganizationId) && m.UserId == userId && m.Role == "admin" && m.Status == "active", ct))
                return true;
            return await context.UserRoles.AsNoTracking().AnyAsync(r => r.UserId == userId && r.RolId == RoleIds.Admin, ct);
        }

        /// <summary>ES: La gestiona quien la creó (entrenador), el administrador de su entidad, o el Admin.</summary>
        private async Task<bool> ManagesAsync(Guid userId, Competition c, CancellationToken ct)
        {
            if (c.OrganizationId is { } org) return await AdministersOrgAsync(userId, org, ct);
            if (c.CreatedById == userId) return true;
            return await context.UserRoles.AsNoTracking().AnyAsync(r => r.UserId == userId && r.RolId == RoleIds.Admin, ct);
        }

        private async Task<bool> AdministersOrgAsync(Guid userId, Guid orgId, CancellationToken ct)
        {
            if (await context.OrganizationMembers.AsNoTracking().AnyAsync(m =>
                    m.OrganizationId == orgId && m.UserId == userId && m.Role == "admin" && m.Status == "active", ct))
                return true;
            return await context.UserRoles.AsNoTracking().AnyAsync(r => r.UserId == userId && r.RolId == RoleIds.Admin, ct);
        }

        /// <summary>ES: A quiénes puede convocar: la entidad a sus atletas activos; el entrenador a los de sus equipos.</summary>
        private async Task<HashSet<Guid>> ManagedAthleteIdsAsync(Guid userId, Competition c, CancellationToken ct)
        {
            if (c.OrganizationId is { } org)
                return (await context.OrganizationMembers.AsNoTracking()
                        .Where(m => m.OrganizationId == org && m.Role == "athlete" && m.Status == "active" && m.UserId != null)
                        .Select(m => m.UserId!.Value).ToListAsync(ct)).ToHashSet();
            return (await context.TeamsUsers.AsNoTracking()
                    .Where(tu => tu.Status && tu.Team!.CoachId == c.CreatedById && tu.Team.Status != false)
                    .Select(tu => tu.UserId).ToListAsync(ct)).ToHashSet();
        }

        /// <summary>ES: Idioma de cada receptor, para sus notificaciones.</summary>
        private async Task<Dictionary<Guid, string>> LanguagesAsync(List<Guid> userIds, CancellationToken ct)
        {
            if (userIds.Count == 0) return new Dictionary<Guid, string>();
            return (await context.Users.AsNoTracking()
                    .Where(u => userIds.Contains(u.UserId))
                    .Select(u => new { u.UserId, u.Language })
                    .ToListAsync(ct))
                .ToDictionary(u => u.UserId, u => ServerTexts.Normalize(u.Language));
        }

        /// <summary>ES: Quién convoca, para los mensajes: la entidad o el entrenador.</summary>
        private async Task<string> ByNameAsync(Competition c, CancellationToken ct)
        {
            if (c.OrganizationId is { } org)
                return await context.Organizations.AsNoTracking().Where(o => o.OrganizationId == org)
                    .Select(o => o.Name).FirstOrDefaultAsync(ct) ?? "Tu entidad";
            return await context.Users.AsNoTracking().Where(u => u.UserId == c.CreatedById)
                .Select(u => (u.FirstName + " " + u.LastName).Trim()).FirstOrDefaultAsync(ct) ?? "Tu entrenador";
        }

        private async Task<CompetitionDto> ToDtoAsync(Competition c, CancellationToken ct)
        {
            var athletes = await context.CompetitionAthletes.AsNoTracking()
                .Where(a => a.CompetitionId == c.CompetitionId)
                .Join(context.Users.AsNoTracking(), a => a.AthleteId, u => u.UserId,
                    (a, u) => new CompetitionAthleteItemDto
                    {
                        AthleteId = a.AthleteId,
                        Name = (u.FirstName + " " + u.LastName).Trim(),
                        Medal = a.Medal,
                        Position = a.Position,
                    })
                .OrderBy(a => a.Name)
                .ToListAsync(ct);
            var guests = await context.CompetitionGuests.AsNoTracking()
                .Where(g => g.CompetitionId == c.CompetitionId && g.LinkedUserId == null)
                .OrderBy(g => g.FirstName).ThenBy(g => g.LastName)
                .Select(g => new CompetitionGuestDto
                {
                    GuestId = g.CompetitionGuestId,
                    FirstName = g.FirstName,
                    LastName = g.LastName,
                    Category = g.Category,
                    Email = g.Email,
                })
                .ToListAsync(ct);
            var pending = await context.CompetitionMatches.AsNoTracking()
                .CountAsync(m => m.CompetitionId == c.CompetitionId && m.Status == "pending", ct);
            return new CompetitionDto
            {
                CompetitionId = c.CompetitionId,
                Name = c.Name,
                Level = c.Level,
                Category = c.Category,
                Modality = c.Modality,
                Location = c.Location,
                PlaceCode = c.PlaceCode,
                StartDate = DateTime.SpecifyKind(c.StartDate, DateTimeKind.Utc),
                EndDate = c.EndDate is { } e ? DateTime.SpecifyKind(e, DateTimeKind.Utc) : null,
                Notes = c.Notes,
                Status = c.Status,
                OrganizationId = c.OrganizationId,
                ResultsPending = c.ResultsPending,
                Athletes = athletes,
                Guests = guests,
                PendingMatches = pending,
            };
        }

        private static string? Clip(string? value, int max)
        {
            var v = value?.Trim();
            if (string.IsNullOrEmpty(v)) return null;
            return v.Length <= max ? v : v[..max];
        }
    }
}
