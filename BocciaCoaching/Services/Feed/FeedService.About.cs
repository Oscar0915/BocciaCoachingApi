using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Feed
{
    /// <summary>ES: Presentación, logros y experiencia del perfil de la comunidad.</summary>
    public sealed class CommunityAboutDto
    {
        public Guid UserId { get; set; }
        public bool IsMe { get; set; }

        /// <summary>ES: Null si el lector no puede ver la presentación.</summary>
        public CommunityIntroDto? Intro { get; set; }
        public List<CommunityItemDto> Achievements { get; set; } = new();
        public List<CommunityItemDto> Experience { get; set; } = new();

        /// <summary>ES: Logros de sus deportistas (null si el lector no puede ver la sección o no hay ninguno).</summary>
        public CommunityAthleteAchievementsDto? Athletes { get; set; }
    }

    /// <summary>ES: Logros en los que sus deportistas marcaron al usuario como entrenador.</summary>
    public sealed class CommunityAthleteAchievementsDto
    {
        /// <summary>ES: Solo se envía al dueño.</summary>
        public string? Visibility { get; set; }
        public int Gold { get; set; }
        public int Silver { get; set; }
        public int Bronze { get; set; }
        public int Tournaments { get; set; }
        public List<CommunityAthleteAchievementDto> Items { get; set; } = new();
    }

    public sealed class CommunityAthleteAchievementDto
    {
        public Guid AchievementId { get; set; }
        public Guid AthleteId { get; set; }
        public string AthleteName { get; set; } = string.Empty;
        public string? AthleteImage { get; set; }
        public string Tournament { get; set; } = string.Empty;
        public DateTime EventDate { get; set; }
        public string Level { get; set; } = "local";
        public string Medal { get; set; } = "participacion";
        public int? Position { get; set; }
        public string? Category { get; set; }
        public string? Modality { get; set; }
        public string? Location { get; set; }

        /// <summary>ES: Equipo con el que compitió el deportista.</summary>
        public string? TeamName { get; set; }

        /// <summary>ES: Los demás entrenadores marcados en el logro.</summary>
        public List<string> OtherCoaches { get; set; } = new();

        /// <summary>ES: Solo para el dueño: lo ocultó de su perfil.</summary>
        public bool Hidden { get; set; }
    }

    public sealed class CommunityVisibilityDto
    {
        public string Visibility { get; set; } = ProfileVisibility.Public;
    }

    public sealed class CommunityShowDto
    {
        public bool Show { get; set; } = true;
    }

    public sealed class CommunityIntroDto
    {
        public string? Headline { get; set; }
        public string? Bio { get; set; }
        public int? YearsExperience { get; set; }
        public string? Education { get; set; }
        public string? Languages { get; set; }
        public string? OtherRoles { get; set; }

        /// <summary>ES: Solo se envía al dueño.</summary>
        public string? Visibility { get; set; }
    }

    public sealed class CommunityItemDto
    {
        public Guid ItemId { get; set; }
        public string Kind { get; set; } = string.Empty;
        public string? Category { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Organization { get; set; }
        public string? Place { get; set; }
        public int? StartYear { get; set; }
        public int? EndYear { get; set; }
        public string? Description { get; set; }

        /// <summary>ES: Solo se envía al dueño.</summary>
        public string? Visibility { get; set; }
    }

    public sealed class UpdateCommunityIntroDto
    {
        public string? Headline { get; set; }
        public string? Bio { get; set; }
        public int? YearsExperience { get; set; }
        public string? Education { get; set; }
        public string? Languages { get; set; }
        public string? OtherRoles { get; set; }
        public string Visibility { get; set; } = ProfileVisibility.Public;
    }

    public sealed class SaveCommunityItemDto
    {
        public string Kind { get; set; } = CommunityItemKinds.Achievement;
        public string? Category { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Organization { get; set; }
        public string? Place { get; set; }
        public int? StartYear { get; set; }
        public int? EndYear { get; set; }
        public string? Description { get; set; }
        public string Visibility { get; set; } = ProfileVisibility.Public;
    }

    /// <summary>ES: Validación y orden de los datos del perfil (sin base de datos, para probarlos aparte).</summary>
    public static class CommunityAbout
    {
        public const int MaxItemsPerKind = 30;
        public const int MaxAthleteAchievements = 100;

        public static string? Trim(string? v, int max)
        {
            var t = (v ?? string.Empty).Trim();
            if (t.Length == 0) return null;
            return t.Length <= max ? t : t[..max];
        }

        /// <summary>ES: Mensaje de error o null si es válido.</summary>
        public static string? Validate(UpdateCommunityIntroDto dto)
        {
            if (ProfileVisibility.Normalize(dto.Visibility) == null) return "Elige quién puede ver tu presentación.";
            if ((dto.Bio ?? string.Empty).Trim().Length > 1000) return "La biografía admite máximo 1000 caracteres.";
            if ((dto.Headline ?? string.Empty).Trim().Length > 120) return "El titular admite máximo 120 caracteres.";
            if (dto.YearsExperience is < 0 or > 70) return "Los años de experiencia deben estar entre 0 y 70.";
            return null;
        }

        /// <summary>ES: Mensaje de error o null si es válido. <paramref name="thisYear"/> limita los años futuros.</summary>
        public static string? Validate(SaveCommunityItemDto dto, int thisYear)
        {
            var kind = (dto.Kind ?? string.Empty).Trim().ToLowerInvariant();
            if (kind != CommunityItemKinds.Achievement && kind != CommunityItemKinds.Experience) return "Tipo no válido.";
            if (string.IsNullOrWhiteSpace(dto.Title)) return kind == CommunityItemKinds.Achievement ? "Escribe el logro." : "Escribe el cargo.";
            if (dto.Title.Trim().Length > 150) return "El título admite máximo 150 caracteres.";
            if ((dto.Description ?? string.Empty).Trim().Length > 500) return "La descripción admite máximo 500 caracteres.";
            if (ProfileVisibility.Normalize(dto.Visibility) == null) return "Elige quién puede verlo.";
            if (kind == CommunityItemKinds.Achievement && dto.Category != null &&
                !CommunityItemKinds.AchievementCategories.Contains(dto.Category.Trim().ToLowerInvariant()))
                return "Tipo de logro no válido.";
            if (dto.StartYear is < 1950 || dto.StartYear > thisYear + 1) return "Año no válido.";
            if (dto.EndYear is < 1950 || dto.EndYear > thisYear + 1) return "Año de fin no válido.";
            if (dto.StartYear != null && dto.EndYear != null && dto.EndYear < dto.StartYear)
                return "El año de fin no puede ser anterior al de inicio.";
            return null;
        }

        /// <summary>
        /// ES: Logros: del más reciente al más antiguo. Experiencia: primero los actuales (sin fin), luego por
        /// año de fin y de inicio, del más reciente al más antiguo.
        /// </summary>
        public static IEnumerable<CommunityProfileItem> Order(IEnumerable<CommunityProfileItem> items) => items
            .OrderBy(i => i.Kind == CommunityItemKinds.Experience && i.EndYear == null ? 0 : 1)
            .ThenByDescending(i => i.EndYear ?? i.StartYear ?? 0)
            .ThenByDescending(i => i.StartYear ?? 0)
            .ThenByDescending(i => i.CreatedAt);
    }

    public sealed partial class FeedService
    {
        public async Task<ResponseContract<CommunityAboutDto>> AboutAsync(Guid me, Guid userId, CancellationToken ct = default)
        {
            if (!await context.Users.AnyAsync(u => u.UserId == userId, ct))
                return ResponseContract<CommunityAboutDto>.NotFound("El usuario no existe.");
            var isMe = userId == me;
            var follows = false;
            var sameTeam = false;
            if (!isMe)
            {
                var v = await ViewerAsync(me, ct);
                if (v.BlockedBy.Contains(userId)) return ResponseContract<CommunityAboutDto>.NotFound("Este perfil no está disponible.");
                follows = v.Following.Contains(userId);
                var theirs = await TeamsOfAsync(userId, ct);
                sameTeam = theirs.Any(v.Teams.Contains);
            }
            bool See(string? visibility) => ProfileVisibility.CanSee(visibility, isMe, follows, sameTeam);

            var profile = await context.CommunityProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId, ct);
            var items = await context.CommunityProfileItems.AsNoTracking().Where(i => i.UserId == userId).ToListAsync(ct);

            CommunityItemDto Map(CommunityProfileItem i) => new()
            {
                ItemId = i.CommunityProfileItemId,
                Kind = i.Kind,
                Category = i.Category,
                Title = i.Title,
                Organization = i.Organization,
                Place = i.Place,
                StartYear = i.StartYear,
                EndYear = i.EndYear,
                Description = i.Description,
                Visibility = isMe ? i.Visibility : null,
            };
            var visible = CommunityAbout.Order(items.Where(i => See(i.Visibility))).ToList();

            var athletes = await AthleteAchievementsAsync(userId, isMe,
                See(profile?.AthletesVisibility ?? ProfileVisibility.Public), profile?.AthletesVisibility, ct);

            return ResponseContract<CommunityAboutDto>.Ok(new CommunityAboutDto
            {
                Athletes = athletes,
                UserId = userId,
                IsMe = isMe,
                Intro = profile == null || !See(profile.Visibility)
                    ? (isMe ? new CommunityIntroDto { Visibility = ProfileVisibility.Public } : null)
                    : new CommunityIntroDto
                    {
                        Headline = profile.Headline,
                        Bio = profile.Bio,
                        YearsExperience = profile.YearsExperience,
                        Education = profile.Education,
                        Languages = profile.Languages,
                        OtherRoles = profile.OtherRoles,
                        Visibility = isMe ? profile.Visibility : null,
                    },
                Achievements = visible.Where(i => i.Kind == CommunityItemKinds.Achievement).Select(Map).ToList(),
                Experience = visible.Where(i => i.Kind == CommunityItemKinds.Experience).Select(Map).ToList(),
            });
        }

        /// <summary>
        /// ES: Logros en los que marcaron al usuario como entrenador. Al dueño le llegan también los ocultos
        /// (marcados) y la visibilidad de la sección; a los demás, solo los visibles si pueden ver la sección.
        /// </summary>
        private async Task<CommunityAthleteAchievementsDto?> AthleteAchievementsAsync(
            Guid coachId, bool isMe, bool canSee, string? visibility, CancellationToken ct)
        {
            if (!canSee) return null;
            var rows = await (from c in context.AthleteAchievementCoaches.AsNoTracking()
                              join a in context.AthleteAchievements.AsNoTracking() on c.AthleteAchievementId equals a.AthleteAchievementId
                              where c.CoachId == coachId && (isMe || c.ShowOnProfile)
                              orderby a.EventDate descending
                              select new { a, c.ShowOnProfile })
                .ToListAsync(ct);
            // Un mismo logro una sola vez (por si quedó marcado dos veces).
            rows = rows.GroupBy(r => r.a.AthleteAchievementId).Select(g => g.First()).ToList();
            if (rows.Count == 0) return isMe ? new CommunityAthleteAchievementsDto { Visibility = visibility ?? ProfileVisibility.Public } : null;

            var shown = rows.Where(r => r.ShowOnProfile).Select(r => r.a).ToList();
            var page = rows.Take(CommunityAbout.MaxAthleteAchievements).ToList();
            var ids = page.Select(r => r.a.AthleteAchievementId).ToList();
            var athleteIds = page.Select(r => r.a.AthleteId).Distinct().ToList();
            var people = await context.Users.AsNoTracking()
                .Where(u => athleteIds.Contains(u.UserId))
                .Select(u => new { u.UserId, u.FirstName, u.LastName, u.Image })
                .ToDictionaryAsync(u => u.UserId, ct);
            var others = await context.AthleteAchievementCoaches.AsNoTracking()
                .Where(c => ids.Contains(c.AthleteAchievementId) && c.CoachId != coachId)
                .Select(c => new { c.AthleteAchievementId, c.CoachId, c.CoachName })
                .ToListAsync(ct);
            var otherIds = others.Where(o => o.CoachId != null).Select(o => o.CoachId!.Value).Distinct().ToList();
            var otherNames = await context.Users.AsNoTracking()
                .Where(u => otherIds.Contains(u.UserId))
                .Select(u => new { u.UserId, u.FirstName, u.LastName })
                .ToDictionaryAsync(u => u.UserId, u => $"{u.FirstName} {u.LastName}".Trim(), ct);

            return new CommunityAthleteAchievementsDto
            {
                Visibility = isMe ? visibility ?? ProfileVisibility.Public : null,
                Gold = shown.Count(a => a.Medal == "oro"),
                Silver = shown.Count(a => a.Medal == "plata"),
                Bronze = shown.Count(a => a.Medal == "bronce"),
                Tournaments = shown.Count,
                Items = page.Select(r =>
                {
                    var a = r.a;
                    var p = people.TryGetValue(a.AthleteId, out var u) ? u : null;
                    return new CommunityAthleteAchievementDto
                    {
                        AchievementId = a.AthleteAchievementId,
                        AthleteId = a.AthleteId,
                        AthleteName = p == null ? "Deportista" : $"{p.FirstName} {p.LastName}".Trim(),
                        AthleteImage = p?.Image,
                        Tournament = a.Tournament,
                        EventDate = a.EventDate,
                        Level = a.Level,
                        Medal = a.Medal,
                        Position = a.Position,
                        Category = a.Category,
                        Modality = a.Modality,
                        Location = a.Location,
                        TeamName = a.TeamName,
                        OtherCoaches = others
                            .Where(o => o.AthleteAchievementId == a.AthleteAchievementId)
                            .Select(o => o.CoachId is { } oid && otherNames.TryGetValue(oid, out var n) ? n : o.CoachName)
                            .Where(n => !string.IsNullOrWhiteSpace(n))
                            .Select(n => n!)
                            .Distinct()
                            .ToList(),
                        Hidden = isMe && !r.ShowOnProfile,
                    };
                }).ToList(),
            };
        }

        public async Task<ResponseContract<CommunityAboutDto>> SetAthletesVisibilityAsync(Guid me, string visibility, CancellationToken ct = default)
        {
            var v = ProfileVisibility.Normalize(visibility);
            if (v == null) return ResponseContract<CommunityAboutDto>.Invalid("Elige quién puede ver los logros de tus deportistas.");
            var p = await context.CommunityProfiles.FirstOrDefaultAsync(x => x.UserId == me, ct);
            if (p == null)
            {
                p = new CommunityProfile { UserId = me };
                context.CommunityProfiles.Add(p);
            }
            p.AthletesVisibility = v;
            p.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            return await AboutAsync(me, me, ct);
        }

        public async Task<ResponseContract<CommunityAboutDto>> ShowAthleteAchievementAsync(Guid me, Guid achievementId, bool show, CancellationToken ct = default)
        {
            var links = await context.AthleteAchievementCoaches
                .Where(c => c.AthleteAchievementId == achievementId && c.CoachId == me).ToListAsync(ct);
            if (links.Count == 0) return ResponseContract<CommunityAboutDto>.NotFound("No te marcaron como entrenador en ese logro.");
            links.ForEach(l => l.ShowOnProfile = show);
            await context.SaveChangesAsync(ct);
            return await AboutAsync(me, me, ct);
        }

        public async Task<ResponseContract<CommunityAboutDto>> UpdateIntroAsync(Guid me, UpdateCommunityIntroDto dto, CancellationToken ct = default)
        {
            var error = CommunityAbout.Validate(dto);
            if (error != null) return ResponseContract<CommunityAboutDto>.Invalid(error);
            var p = await context.CommunityProfiles.FirstOrDefaultAsync(x => x.UserId == me, ct);
            if (p == null)
            {
                p = new CommunityProfile { UserId = me };
                context.CommunityProfiles.Add(p);
            }
            p.Headline = CommunityAbout.Trim(dto.Headline, 120);
            p.Bio = CommunityAbout.Trim(dto.Bio, 1000);
            p.YearsExperience = dto.YearsExperience;
            p.Education = CommunityAbout.Trim(dto.Education, 120);
            p.Languages = CommunityAbout.Trim(dto.Languages, 120);
            p.OtherRoles = CommunityAbout.Trim(dto.OtherRoles, 120);
            p.Visibility = ProfileVisibility.Normalize(dto.Visibility)!;
            p.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            return await AboutAsync(me, me, ct);
        }

        public async Task<ResponseContract<CommunityAboutDto>> SaveItemAsync(Guid me, Guid? itemId, SaveCommunityItemDto dto, CancellationToken ct = default)
        {
            var error = CommunityAbout.Validate(dto, DateTime.UtcNow.Year);
            if (error != null) return ResponseContract<CommunityAboutDto>.Invalid(error);
            var kind = dto.Kind.Trim().ToLowerInvariant();

            CommunityProfileItem? item;
            if (itemId == null)
            {
                var count = await context.CommunityProfileItems.CountAsync(i => i.UserId == me && i.Kind == kind, ct);
                if (count >= CommunityAbout.MaxItemsPerKind)
                    return ResponseContract<CommunityAboutDto>.Invalid($"Puedes tener máximo {CommunityAbout.MaxItemsPerKind} en esta sección.");
                item = new CommunityProfileItem
                {
                    CommunityProfileItemId = Guid.NewGuid(),
                    UserId = me,
                    CreatedAt = DateTime.UtcNow,
                };
                context.CommunityProfileItems.Add(item);
            }
            else
            {
                item = await context.CommunityProfileItems.FirstOrDefaultAsync(i => i.CommunityProfileItemId == itemId && i.UserId == me, ct);
                if (item == null) return ResponseContract<CommunityAboutDto>.NotFound("No encontramos ese elemento de tu perfil.");
            }
            item.Kind = kind;
            item.Category = kind == CommunityItemKinds.Achievement ? CommunityAbout.Trim(dto.Category, 16)?.ToLowerInvariant() : null;
            item.Title = CommunityAbout.Trim(dto.Title, 150)!;
            item.Organization = CommunityAbout.Trim(dto.Organization, 150);
            item.Place = CommunityAbout.Trim(dto.Place, 120);
            item.StartYear = dto.StartYear;
            item.EndYear = kind == CommunityItemKinds.Experience ? dto.EndYear : null;
            item.Description = CommunityAbout.Trim(dto.Description, 500);
            item.Visibility = ProfileVisibility.Normalize(dto.Visibility)!;
            item.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            return await AboutAsync(me, me, ct);
        }

        public async Task<ResponseContract<CommunityAboutDto>> DeleteItemAsync(Guid me, Guid itemId, CancellationToken ct = default)
        {
            var item = await context.CommunityProfileItems.FirstOrDefaultAsync(i => i.CommunityProfileItemId == itemId && i.UserId == me, ct);
            if (item == null) return ResponseContract<CommunityAboutDto>.NotFound("No encontramos ese elemento de tu perfil.");
            context.CommunityProfileItems.Remove(item);
            await context.SaveChangesAsync(ct);
            return await AboutAsync(me, me, ct);
        }
    }
}
