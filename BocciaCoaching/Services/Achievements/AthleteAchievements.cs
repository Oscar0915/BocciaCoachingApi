using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.Achievements;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: Logro deportivo que registra el atleta: torneo en el que participó, nivel
    /// (local, regional, nacional, internacional), resultado (medalla o puesto) y el
    /// entrenador que lo tenía a cargo (usuario de la app o solo su nombre).
    /// </summary>
    [Table("AthleteAchievement")]
    public class AthleteAchievement
    {
        [Key]
        public Guid AthleteAchievementId { get; set; } = Guid.NewGuid();

        public Guid AthleteId { get; set; }

        /// <summary>ES: Nombre del torneo o competencia.</summary>
        [MaxLength(200)]
        public string Tournament { get; set; } = string.Empty;

        public DateTime EventDate { get; set; }

        /// <summary>ES: local | regional | nacional | internacional</summary>
        [MaxLength(20)]
        public string Level { get; set; } = "local";

        /// <summary>ES: Ciudad / país del torneo.</summary>
        [MaxLength(150)]
        public string? Location { get; set; }

        /// <summary>ES: Ciudad o región del catálogo geográfico (municipio (DIVIPOLA/IBGE), ISO 3166-2 o país).</summary>
        [MaxLength(10)]
        public string? PlaceCode { get; set; }

        /// <summary>ES: Clasificación en la que compitió (BC1, BC2…).</summary>
        [MaxLength(20)]
        public string? Category { get; set; }

        /// <summary>ES: individual | parejas | equipos</summary>
        [MaxLength(20)]
        public string? Modality { get; set; }

        /// <summary>ES: oro | plata | bronce | participacion</summary>
        [MaxLength(20)]
        public string Medal { get; set; } = "participacion";

        /// <summary>ES: Puesto final (opcional, ej. 4).</summary>
        public int? Position { get; set; }

        /// <summary>ES: Entrenador de la app que lo tenía a cargo.</summary>
        public Guid? CoachId { get; set; }

        /// <summary>ES: Nombre del entrenador (si no está en la app, o copia del nombre).</summary>
        [MaxLength(150)]
        public string? CoachName { get; set; }

        /// <summary>
        /// ES: Equipo de la app con el que compitió (opcional). El logro es del
        /// atleta: se sigue viendo aunque cambie de equipo o el equipo se borre.
        /// </summary>
        public Guid? TeamId { get; set; }

        /// <summary>ES: Equipo, club o selección con el que compitió (copia del nombre o texto libre).</summary>
        [MaxLength(150)]
        public string? TeamName { get; set; }

        [MaxLength(1000)]
        public string? Notes { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    /// <summary>
    /// ES: Entrenador que comparte un logro del atleta (puede haber varios: selección, región y club).
    /// Usuario de la app (<see cref="CoachId"/>) o solo su nombre. El entrenador decide si el logro
    /// se muestra en su perfil de la comunidad.
    /// </summary>
    [Table("AthleteAchievementCoach")]
    public class AthleteAchievementCoach
    {
        [Key]
        public Guid AthleteAchievementCoachId { get; set; } = Guid.NewGuid();

        public Guid AthleteAchievementId { get; set; }

        public Guid? CoachId { get; set; }

        [MaxLength(150)]
        public string? CoachName { get; set; }

        /// <summary>ES: Equipo por el que se le reconoce (ej. el club o la región del atleta).</summary>
        [MaxLength(150)]
        public string? TeamName { get; set; }

        /// <summary>ES: El entrenador lo muestra en su perfil de la comunidad.</summary>
        public bool ShowOnProfile { get; set; } = true;

        public DateTime CreatedAt { get; set; }
    }
}

namespace BocciaCoaching.Models.DTO.Achievements
{
    /// <summary>ES: Entrenador marcado en un logro.</summary>
    public class AchievementCoachRefDto
    {
        public Guid? CoachId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Image { get; set; }
        public string? TeamName { get; set; }
    }

    public class AchievementDto
    {
        public Guid? AchievementId { get; set; }
        public Guid? AthleteId { get; set; }
        public string Tournament { get; set; } = string.Empty;
        public DateTime EventDate { get; set; }
        public string Level { get; set; } = "local";
        public string? Location { get; set; }
        /// <summary>ES: Código del lugar (municipio, departamento o país).</summary>
        public string? PlaceCode { get; set; }
        /// <summary>ES: "Montería, Córdoba, Colombia" (solo lectura).</summary>
        public string? PlaceName { get; set; }
        public string? Category { get; set; }
        public string? Modality { get; set; }
        public string Medal { get; set; } = "participacion";
        public int? Position { get; set; }
        public Guid? CoachId { get; set; }
        public string? CoachName { get; set; }
        public string? CoachImage { get; set; }
        /// <summary>
        /// ES: Todos los entrenadores que comparten el logro. Al guardar, si viene (aunque vacío) reemplaza
        /// a <see cref="CoachId"/>/<see cref="CoachName"/>, que quedan con el primero por compatibilidad.
        /// </summary>
        public List<AchievementCoachRefDto>? Coaches { get; set; }
        /// <summary>ES: Equipo de la app con el que compitió (opcional).</summary>
        public Guid? TeamId { get; set; }
        /// <summary>ES: Equipo, club o selección con el que compitió.</summary>
        public string? TeamName { get; set; }
        public string? Notes { get; set; }
    }

    /// <summary>ES: Medallas del atleta con un equipo o club (vista transversal).</summary>
    public class AchievementTeamTallyDto
    {
        public Guid? TeamId { get; set; }
        /// <summary>ES: Nombre del equipo o "Sin equipo registrado".</summary>
        public string Name { get; set; } = string.Empty;
        /// <summary>ES: El atleta sigue en ese equipo.</summary>
        public bool Current { get; set; }
        public int Gold { get; set; }
        public int Silver { get; set; }
        public int Bronze { get; set; }
        public int Tournaments { get; set; }
    }

    /// <summary>ES: Equipo o club que el atleta puede asociar a un logro.</summary>
    public class AchievementTeamDto
    {
        public Guid? TeamId { get; set; }
        public string Name { get; set; } = string.Empty;
        /// <summary>ES: true = equipo actual de la app; false = usado en logros anteriores.</summary>
        public bool Current { get; set; }
    }

    /// <summary>ES: Logros y resumen (medallero) de un atleta.</summary>
    public class AchievementsDto
    {
        public Guid AthleteId { get; set; }
        public string AthleteName { get; set; } = string.Empty;
        public int Gold { get; set; }
        public int Silver { get; set; }
        public int Bronze { get; set; }
        public int Tournaments { get; set; }
        public Dictionary<string, int> ByLevel { get; set; } = new();
        /// <summary>ES: Medallas por equipo o club, de todos los equipos en los que ha estado.</summary>
        public List<AchievementTeamTallyDto> ByTeam { get; set; } = new();
        public List<AchievementDto> Items { get; set; } = new();
    }

    /// <summary>ES: Medallero resumido de un atleta (miniaturas de perfil).</summary>
    public class MedalTallyDto
    {
        public Guid AthleteId { get; set; }
        public int Gold { get; set; }
        public int Silver { get; set; }
        public int Bronze { get; set; }
        public int Tournaments { get; set; }
    }

    /// <summary>ES: Entrenador que el atleta puede asociar a un logro.</summary>
    public class AchievementCoachDto
    {
        public Guid CoachId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Image { get; set; }
        public string? TeamName { get; set; }
        /// <summary>ES: true = entrenador de un equipo actual; false = de logros anteriores.</summary>
        public bool Current { get; set; } = true;
    }
}

namespace BocciaCoaching.Services.Achievements
{
    public interface IAchievementService
    {
        Task<ResponseContract<AchievementsDto>> ListAsync(Guid requesterId, Guid athleteId, bool isAdmin, CancellationToken ct = default);
        Task<ResponseContract<AchievementDto>> SaveAsync(Guid athleteId, Guid? id, AchievementDto dto, CancellationToken ct = default);
        Task<ResponseContract<bool>> DeleteAsync(Guid athleteId, Guid id, CancellationToken ct = default);
        Task<ResponseContract<List<AchievementCoachDto>>> CoachesAsync(Guid athleteId, CancellationToken ct = default);
        Task<ResponseContract<List<AchievementTeamDto>>> TeamsAsync(Guid athleteId, CancellationToken ct = default);
        Task<ResponseContract<List<MedalTallyDto>>> MedalsAsync(Guid requesterId, IReadOnlyCollection<Guid> athleteIds, bool isAdmin, CancellationToken ct = default);
    }

    public sealed class AchievementService(ApplicationDbContext context, INotifier notifier) : IAchievementService
    {
        public static readonly string[] Levels = { "local", "regional", "nacional", "internacional" };
        public static readonly string[] Medals = { "oro", "plata", "bronce", "participacion" };
        public static readonly string[] Modalities = { "individual", "parejas", "equipos" };
        public const int MaxCoaches = 8;

        public async Task<ResponseContract<AchievementsDto>> ListAsync(
            Guid requesterId, Guid athleteId, bool isAdmin, CancellationToken ct = default)
        {
            if (requesterId != athleteId && !isAdmin && !await CoachesAthleteAsync(requesterId, athleteId, ct))
                return ResponseContract<AchievementsDto>.Forbidden("Solo el atleta y sus entrenadores pueden ver sus logros.");

            var athlete = await context.Users.AsNoTracking()
                .Where(u => u.UserId == athleteId)
                .Select(u => new { u.FirstName, u.LastName })
                .FirstOrDefaultAsync(ct);
            if (athlete == null) return ResponseContract<AchievementsDto>.NotFound("No encontramos al atleta.");

            var rows = await context.AthleteAchievements.AsNoTracking()
                .Where(a => a.AthleteId == athleteId)
                .OrderByDescending(a => a.EventDate)
                .ToListAsync(ct);

            var achievementIds = rows.Select(r => r.AthleteAchievementId).ToList();
            var links = await context.AthleteAchievementCoaches.AsNoTracking()
                .Where(c => achievementIds.Contains(c.AthleteAchievementId))
                .OrderBy(c => c.CreatedAt)
                .ToListAsync(ct);
            var coachIds = rows.Where(r => r.CoachId != null).Select(r => r.CoachId!.Value)
                .Concat(links.Where(l => l.CoachId != null).Select(l => l.CoachId!.Value))
                .Distinct().ToList();
            var coaches = await context.Users.AsNoTracking()
                .Where(u => coachIds.Contains(u.UserId))
                .Select(u => new { u.UserId, u.FirstName, u.LastName, u.Image })
                .ToDictionaryAsync(u => u.UserId, ct);

            // Nombre vigente de los equipos que aún existen (si los renombraron).
            var teamIds = rows.Where(r => r.TeamId != null).Select(r => r.TeamId!.Value).Distinct().ToList();
            var teamNames = await context.Teams.AsNoTracking()
                .Where(t => teamIds.Contains(t.TeamId))
                .Select(t => new { t.TeamId, t.NameTeam })
                .ToDictionaryAsync(t => t.TeamId, t => t.NameTeam, ct);
            var currentTeams = await context.TeamsUsers.AsNoTracking()
                .Where(tu => tu.UserId == athleteId)
                .Select(tu => tu.TeamId)
                .ToListAsync(ct);

            var items = rows.Select(r =>
            {
                var dto = ToDto(r);
                if (r.TeamId is { } tid && teamNames.TryGetValue(tid, out var tn) && !string.IsNullOrWhiteSpace(tn))
                    dto.TeamName = tn.Trim();
                if (r.CoachId is { } cid && coaches.TryGetValue(cid, out var c))
                {
                    dto.CoachName = $"{c.FirstName} {c.LastName}".Trim();
                    dto.CoachImage = c.Image;
                }
                var mine = links.Where(l => l.AthleteAchievementId == r.AthleteAchievementId).ToList();
                dto.Coaches = mine.Count > 0
                    ? mine.Select(l =>
                    {
                        var found = l.CoachId is { } lid && coaches.TryGetValue(lid, out var u) ? u : null;
                        return new AchievementCoachRefDto
                        {
                            CoachId = l.CoachId,
                            Name = found != null ? $"{found.FirstName} {found.LastName}".Trim() : (l.CoachName ?? "Entrenador"),
                            Image = found?.Image,
                            TeamName = l.TeamName,
                        };
                    }).ToList()
                    : (dto.CoachName != null
                        ? new List<AchievementCoachRefDto> { new() { CoachId = dto.CoachId, Name = dto.CoachName, Image = dto.CoachImage } }
                        : new List<AchievementCoachRefDto>());
                return dto;
            }).ToList();

            return ResponseContract<AchievementsDto>.Ok(new AchievementsDto
            {
                AthleteId = athleteId,
                AthleteName = $"{athlete.FirstName} {athlete.LastName}".Trim(),
                Gold = rows.Count(r => r.Medal == "oro"),
                Silver = rows.Count(r => r.Medal == "plata"),
                Bronze = rows.Count(r => r.Medal == "bronce"),
                Tournaments = rows.Count,
                ByLevel = Levels.ToDictionary(l => l, l => rows.Count(r => r.Level == l)),
                ByTeam = items
                    .GroupBy(i => i.TeamId?.ToString() ?? (i.TeamName ?? string.Empty).Trim().ToLowerInvariant())
                    .Select(g =>
                    {
                        var first = g.First();
                        return new AchievementTeamTallyDto
                        {
                            TeamId = first.TeamId,
                            Name = string.IsNullOrWhiteSpace(first.TeamName) ? "Sin equipo registrado" : first.TeamName!.Trim(),
                            Current = first.TeamId is { } t && currentTeams.Contains(t),
                            Gold = g.Count(i => i.Medal == "oro"),
                            Silver = g.Count(i => i.Medal == "plata"),
                            Bronze = g.Count(i => i.Medal == "bronce"),
                            Tournaments = g.Count(),
                        };
                    })
                    .OrderByDescending(t => t.Gold).ThenByDescending(t => t.Silver).ThenByDescending(t => t.Bronze)
                    .ThenByDescending(t => t.Tournaments)
                    .ToList(),
                Items = items,
            });
        }

        public async Task<ResponseContract<AchievementDto>> SaveAsync(
            Guid athleteId, Guid? id, AchievementDto dto, CancellationToken ct = default)
        {
            var tournament = (dto.Tournament ?? string.Empty).Trim();
            if (tournament.Length == 0) return ResponseContract<AchievementDto>.Invalid("Escribe el nombre del torneo.");
            if (tournament.Length > 200) return ResponseContract<AchievementDto>.Invalid("El nombre del torneo es muy largo.");
            var level = Normalize(dto.Level, Levels);
            if (level == null) return ResponseContract<AchievementDto>.Invalid("El nivel debe ser local, regional, nacional o internacional.");
            var medal = Normalize(dto.Medal, Medals) ?? "participacion";
            var modality = Normalize(dto.Modality, Modalities);
            if (dto.EventDate.Date > DateTime.Today.AddDays(1))
                return ResponseContract<AchievementDto>.Invalid("La fecha del torneo no puede ser futura.");
            if (dto.Position is < 1 or > 500) return ResponseContract<AchievementDto>.Invalid("El puesto debe estar entre 1 y 500.");

            // Entrenadores: de la app (de sus equipos o de logros anteriores) o solo el nombre. Puede haber
            // varios (selección, región y club); el primero queda en CoachId/CoachName por compatibilidad.
            var requested = dto.Coaches
                ?? ((dto.CoachId is { } oneId && oneId != Guid.Empty) || !string.IsNullOrWhiteSpace(dto.CoachName)
                    ? new List<AchievementCoachRefDto> { new() { CoachId = dto.CoachId, Name = dto.CoachName ?? string.Empty } }
                    : new List<AchievementCoachRefDto>());
            if (requested.Count > MaxCoaches)
                return ResponseContract<AchievementDto>.Invalid($"Puedes marcar máximo {MaxCoaches} entrenadores por logro.");
            var options = requested.Any(r => r.CoachId is { } x && x != Guid.Empty)
                ? (await CoachesAsync(athleteId, ct)).Data ?? new List<AchievementCoachDto>()
                : new List<AchievementCoachDto>();
            var chosen = new List<AthleteAchievementCoach>();
            foreach (var r in requested)
            {
                if (r.CoachId is { } cid && cid != Guid.Empty)
                {
                    var allowed = options.FirstOrDefault(c => c.CoachId == cid);
                    if (allowed == null)
                        return ResponseContract<AchievementDto>.Invalid("Uno de los entrenadores no está en tus equipos. Escribe su nombre.");
                    if (chosen.Any(c => c.CoachId == cid)) continue;
                    chosen.Add(new AthleteAchievementCoach
                    {
                        CoachId = cid,
                        CoachName = Clean(allowed.Name, 150),
                        TeamName = Clean(r.TeamName, 150) ?? Clean(allowed.TeamName, 150),
                    });
                }
                else
                {
                    var name = Clean(r.Name, 150);
                    if (name == null || name.Length < 3) continue;
                    if (chosen.Any(c => c.CoachId == null && string.Equals(c.CoachName, name, StringComparison.OrdinalIgnoreCase))) continue;
                    chosen.Add(new AthleteAchievementCoach { CoachName = name, TeamName = Clean(r.TeamName, 150) });
                }
            }
            Guid? coachId = chosen.FirstOrDefault()?.CoachId;
            string? coachName = chosen.FirstOrDefault()?.CoachName;

            // Equipo o club: de la app (actual o de logros anteriores) o solo el nombre.
            Guid? teamId = null;
            string? teamName = Clean(dto.TeamName, 150);
            if (dto.TeamId is { } tid && tid != Guid.Empty)
            {
                var team = (await TeamsAsync(athleteId, ct)).Data?.FirstOrDefault(t => t.TeamId == tid);
                if (team == null)
                    return ResponseContract<AchievementDto>.Invalid("Ese equipo no está entre los tuyos. Escribe su nombre.");
                teamId = tid;
                teamName = Clean(team.Name, 150);
            }

            AthleteAchievement? a;
            var previousCoaches = new List<AthleteAchievementCoach>();
            if (id is { } existing)
            {
                a = await context.AthleteAchievements.FirstOrDefaultAsync(x => x.AthleteAchievementId == existing && x.AthleteId == athleteId, ct);
                if (a == null) return ResponseContract<AchievementDto>.NotFound("No encontramos ese logro.");
                previousCoaches = await context.AthleteAchievementCoaches
                    .Where(c => c.AthleteAchievementId == a.AthleteAchievementId).ToListAsync(ct);
                a.UpdatedAt = DateTime.Now;
            }
            else
            {
                a = new AthleteAchievement { AthleteId = athleteId, CreatedAt = DateTime.Now };
                context.AthleteAchievements.Add(a);
            }

            a.Tournament = tournament;
            a.EventDate = dto.EventDate.Date;
            a.Level = level;
            a.PlaceCode = BocciaCoaching.Services.Geo.GeoCatalog.CleanCode(dto.PlaceCode);
            a.Location = Clean(dto.Location, 150) ?? Clean(BocciaCoaching.Services.Geo.GeoCatalog.DisplayOf(a.PlaceCode), 150);
            a.Category = Clean(dto.Category, 20)?.ToUpperInvariant();
            a.Modality = modality;
            a.Medal = medal;
            a.Position = dto.Position;
            a.CoachId = coachId;
            a.CoachName = coachName;
            a.TeamId = teamId;
            a.TeamName = teamName;
            a.Notes = Clean(dto.Notes, 1000);

            // Reemplaza los entrenadores; quien ya estaba conserva si lo muestra o no en su perfil.
            var now = DateTime.Now;
            foreach (var c in chosen)
            {
                var before = previousCoaches.FirstOrDefault(p =>
                    c.CoachId != null ? p.CoachId == c.CoachId
                        : p.CoachId == null && string.Equals(p.CoachName, c.CoachName, StringComparison.OrdinalIgnoreCase));
                c.AthleteAchievementId = a.AthleteAchievementId;
                c.ShowOnProfile = before?.ShowOnProfile ?? true;
                c.CreatedAt = before?.CreatedAt ?? now;
            }
            context.AthleteAchievementCoaches.RemoveRange(previousCoaches);
            context.AthleteAchievementCoaches.AddRange(chosen);
            await context.SaveChangesAsync(ct);

            // Aviso a cada entrenador de la app que el atleta acaba de reconocer en el logro.
            var newcomers = chosen
                .Where(c => c.CoachId is { } id && id != athleteId && previousCoaches.All(p => p.CoachId != id))
                .Select(c => c.CoachId!.Value)
                .ToList();
            if (newcomers.Count > 0)
            {
                var athleteName = await context.Users.AsNoTracking()
                    .Where(u => u.UserId == athleteId)
                    .Select(u => (u.FirstName + " " + u.LastName).Trim())
                    .FirstOrDefaultAsync(ct) ?? "Un atleta";
                var what = medal switch
                {
                    "oro" => "medalla de oro",
                    "plata" => "medalla de plata",
                    "bronce" => "medalla de bronce",
                    _ => "participación",
                };
                foreach (var notifyId in newcomers)
                {
                    try
                    {
                        await notifier.NotifyAsync(notifyId, athleteId, NotificationKinds.General, "Te reconocieron en un logro",
                            $"{athleteName} registró su {what} en {tournament} y te marcó como su entrenador. " +
                            "Puedes decidir si se muestra en tu perfil de la comunidad.",
                            a.AthleteAchievementId, ct, NotificationTargets.Achievements(athleteId));
                    }
                    catch { /* el logro ya quedó guardado */ }
                }
            }

            var result = ToDto(a);
            result.Coaches = chosen.Select(c => new AchievementCoachRefDto
            {
                CoachId = c.CoachId,
                Name = c.CoachName ?? "Entrenador",
                TeamName = c.TeamName,
            }).ToList();
            return ResponseContract<AchievementDto>.Ok(result, id == null ? "Logro agregado" : "Logro actualizado");
        }

        public async Task<ResponseContract<bool>> DeleteAsync(Guid athleteId, Guid id, CancellationToken ct = default)
        {
            var a = await context.AthleteAchievements.FirstOrDefaultAsync(x => x.AthleteAchievementId == id && x.AthleteId == athleteId, ct);
            if (a == null) return ResponseContract<bool>.NotFound("No encontramos ese logro.");
            context.AthleteAchievementCoaches.RemoveRange(
                await context.AthleteAchievementCoaches.Where(c => c.AthleteAchievementId == id).ToListAsync(ct));
            context.AthleteAchievements.Remove(a);
            await context.SaveChangesAsync(ct);
            return ResponseContract<bool>.Ok(true, "Logro eliminado");
        }

        /// <summary>
        /// ES: Entrenadores que el atleta puede asociar a un logro: los de sus equipos
        /// actuales y los que ya marcó en logros con otros equipos.
        /// </summary>
        public async Task<ResponseContract<List<AchievementCoachDto>>> CoachesAsync(Guid athleteId, CancellationToken ct = default)
        {
            var current = await CurrentCoachesAsync(athleteId, ct);
            var known = current.Select(c => c.CoachId).ToHashSet();

            var past = await context.AthleteAchievements.AsNoTracking()
                .Where(a => a.AthleteId == athleteId && a.CoachId != null)
                .OrderByDescending(a => a.EventDate)
                .Select(a => new { CoachId = a.CoachId!.Value, a.TeamName })
                .ToListAsync(ct);
            var linked = await (from c in context.AthleteAchievementCoaches.AsNoTracking()
                                join a in context.AthleteAchievements.AsNoTracking() on c.AthleteAchievementId equals a.AthleteAchievementId
                                where a.AthleteId == athleteId && c.CoachId != null
                                orderby a.EventDate descending
                                select new { CoachId = c.CoachId!.Value, c.TeamName })
                .ToListAsync(ct);
            past = past.Concat(linked).ToList();
            var pastIds = past.Select(p => p.CoachId).Where(id => !known.Contains(id)).Distinct().ToList();
            var users = await context.Users.AsNoTracking()
                .Where(u => pastIds.Contains(u.UserId))
                .Select(u => new { u.UserId, u.FirstName, u.LastName, u.Image })
                .ToListAsync(ct);

            var list = current.Concat(users.Select(u => new AchievementCoachDto
                {
                    CoachId = u.UserId,
                    Name = $"{u.FirstName} {u.LastName}".Trim(),
                    Image = u.Image,
                    TeamName = past.FirstOrDefault(p => p.CoachId == u.UserId)?.TeamName,
                    Current = false,
                }))
                .ToList();
            return ResponseContract<List<AchievementCoachDto>>.Ok(list);
        }

        /// <summary>
        /// ES: Equipos que el atleta puede asociar a un logro: sus equipos actuales y
        /// los equipos o clubes que ya usó en logros anteriores.
        /// </summary>
        public async Task<ResponseContract<List<AchievementTeamDto>>> TeamsAsync(Guid athleteId, CancellationToken ct = default)
        {
            var current = await context.TeamsUsers.AsNoTracking()
                .Where(tu => tu.UserId == athleteId)
                .Select(tu => new { tu.TeamId, tu.Team!.NameTeam })
                .ToListAsync(ct);
            var list = current
                .GroupBy(t => t.TeamId)
                .Select(g => new AchievementTeamDto { TeamId = g.Key, Name = (g.First().NameTeam ?? "Equipo").Trim(), Current = true })
                .OrderBy(t => t.Name)
                .ToList();

            var past = await context.AthleteAchievements.AsNoTracking()
                .Where(a => a.AthleteId == athleteId && (a.TeamId != null || a.TeamName != null))
                .OrderByDescending(a => a.EventDate)
                .Select(a => new { a.TeamId, a.TeamName })
                .ToListAsync(ct);
            foreach (var p in past)
            {
                var name = (p.TeamName ?? string.Empty).Trim();
                if (p.TeamId is { } id ? list.Any(t => t.TeamId == id)
                    : name.Length == 0 || list.Any(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase)))
                    continue;
                list.Add(new AchievementTeamDto { TeamId = p.TeamId, Name = name.Length == 0 ? "Equipo" : name, Current = false });
            }
            return ResponseContract<List<AchievementTeamDto>>.Ok(list);
        }

        /// <summary>ES: Entrenadores de los equipos actuales del atleta (dueños y entrenadores miembros).</summary>
        private async Task<List<AchievementCoachDto>> CurrentCoachesAsync(Guid athleteId, CancellationToken ct)
        {
            var teamIds = await context.TeamsUsers.AsNoTracking()
                .Where(tu => tu.UserId == athleteId)
                .Select(tu => tu.TeamId)
                .Distinct()
                .ToListAsync(ct);

            var owners = await context.Teams.AsNoTracking()
                .Where(t => teamIds.Contains(t.TeamId))
                .Select(t => new { t.CoachId, t.NameTeam, t.Coach!.FirstName, t.Coach.LastName, t.Coach.Image })
                .ToListAsync(ct);

            var members = await context.TeamsUsers.AsNoTracking()
                .Where(tu => teamIds.Contains(tu.TeamId) && tu.UserId != athleteId &&
                             tu.User!.UserRoles!.Any(ur => ur.RolId == RoleIds.Coach))
                .Select(tu => new { CoachId = tu.UserId, tu.Team!.NameTeam, tu.User!.FirstName, tu.User.LastName, tu.User.Image })
                .ToListAsync(ct);

            var list = owners.Select(o => new AchievementCoachDto
                {
                    CoachId = o.CoachId,
                    Name = $"{o.FirstName} {o.LastName}".Trim(),
                    Image = o.Image,
                    TeamName = o.NameTeam,
                })
                .Concat(members.Select(m => new AchievementCoachDto
                {
                    CoachId = m.CoachId,
                    Name = $"{m.FirstName} {m.LastName}".Trim(),
                    Image = m.Image,
                    TeamName = m.NameTeam,
                }))
                .Where(c => c.CoachId != Guid.Empty && c.CoachId != athleteId)
                .GroupBy(c => c.CoachId)
                .Select(g => g.First())
                .OrderBy(c => c.Name)
                .ToList();

            return list;
        }

        /// <summary>
        /// Medallas de varios atletas a la vez. Solo devuelve los que el usuario
        /// puede ver: el mismo, o atletas de equipos donde es entrenador o miembro.
        /// </summary>
        public async Task<ResponseContract<List<MedalTallyDto>>> MedalsAsync(
            Guid requesterId, IReadOnlyCollection<Guid> athleteIds, bool isAdmin, CancellationToken ct = default)
        {
            var ids = athleteIds.Where(i => i != Guid.Empty).Distinct().Take(500).ToList();
            if (ids.Count == 0) return ResponseContract<List<MedalTallyDto>>.Ok(new List<MedalTallyDto>());

            var allowed = ids;
            if (!isAdmin)
            {
                var teamIds = await context.Teams.AsNoTracking()
                    .Where(t => t.CoachId == requesterId)
                    .Select(t => t.TeamId)
                    .Union(context.TeamsUsers.AsNoTracking()
                        .Where(tu => tu.UserId == requesterId)
                        .Select(tu => tu.TeamId))
                    .ToListAsync(ct);

                var inTeams = await context.TeamsUsers.AsNoTracking()
                    .Where(tu => teamIds.Contains(tu.TeamId) && ids.Contains(tu.UserId))
                    .Select(tu => tu.UserId)
                    .Distinct()
                    .ToListAsync(ct);

                allowed = ids.Where(i => i == requesterId || inTeams.Contains(i)).ToList();
            }

            var rows = await context.AthleteAchievements.AsNoTracking()
                .Where(a => allowed.Contains(a.AthleteId))
                .GroupBy(a => a.AthleteId)
                .Select(g => new MedalTallyDto
                {
                    AthleteId = g.Key,
                    Gold = g.Count(a => a.Medal == "oro"),
                    Silver = g.Count(a => a.Medal == "plata"),
                    Bronze = g.Count(a => a.Medal == "bronce"),
                    Tournaments = g.Count(),
                })
                .ToListAsync(ct);

            return ResponseContract<List<MedalTallyDto>>.Ok(rows);
        }

        private async Task<bool> CoachesAthleteAsync(Guid coachId, Guid athleteId, CancellationToken ct)
        {
            // Solo sus entrenadores actuales (no los de equipos anteriores).
            var coachList = await CurrentCoachesAsync(athleteId, ct);
            return coachList.Any(c => c.CoachId == coachId);
        }

        private static string? Normalize(string? value, string[] allowed)
        {
            var v = (value ?? string.Empty).Trim().ToLowerInvariant()
                .Replace("ó", "o").Replace("í", "i");
            return allowed.Contains(v) ? v : null;
        }

        private static string? Clean(string? value, int max)
        {
            var v = value?.Trim();
            if (string.IsNullOrEmpty(v)) return null;
            return v.Length > max ? v[..max] : v;
        }

        private static AchievementDto ToDto(AthleteAchievement a) => new()
        {
            AchievementId = a.AthleteAchievementId,
            AthleteId = a.AthleteId,
            Tournament = a.Tournament,
            EventDate = a.EventDate,
            Level = a.Level,
            Location = a.Location,
            PlaceCode = a.PlaceCode,
            PlaceName = BocciaCoaching.Services.Geo.GeoCatalog.DisplayOf(a.PlaceCode),
            Category = a.Category,
            Modality = a.Modality,
            Medal = a.Medal,
            Position = a.Position,
            CoachId = a.CoachId,
            CoachName = a.CoachName,
            TeamId = a.TeamId,
            TeamName = a.TeamName,
            Notes = a.Notes,
        };
    }
}
