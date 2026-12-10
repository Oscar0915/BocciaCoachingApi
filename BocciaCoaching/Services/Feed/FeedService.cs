using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Geo;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Feed
{
    // ── DTOs ─────────────────────────────────────────────────────────

    public sealed class FeedAuthorDto
    {
        public Guid UserId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Image { get; set; }
        public bool Verified { get; set; }
        /// <summary>ES: coach | athlete | admin.</summary>
        public string Role { get; set; } = "athlete";
        public string? Category { get; set; }
        public string? TeamName { get; set; }
        /// <summary>ES: club | liga | regional | federacion (del equipo de mayor nivel).</summary>
        public string? TeamLevel { get; set; }
    }

    public sealed class FeedImageDto
    {
        public Guid ImageId { get; set; }
        /// <summary>ES: Ruta relativa a la API: /api/v1/feed/images/{id}.</summary>
        public string Url { get; set; } = string.Empty;
    }

    public sealed class FeedPostDto
    {
        public Guid PostId { get; set; }
        public FeedAuthorDto Author { get; set; } = new();
        public string Text { get; set; } = string.Empty;
        public string Audience { get; set; } = FeedAudiences.Followers;
        /// <summary>ES: "Global", "Colombia", "Antioquia", nombre del equipo o "Seguidores".</summary>
        public string AudienceLabel { get; set; } = string.Empty;
        public Guid? TeamId { get; set; }
        public List<FeedImageDto> Images { get; set; } = new();
        public Dictionary<string, int> Reactions { get; set; } = new();
        public int ReactionCount { get; set; }
        public string? MyReaction { get; set; }
        public int CommentCount { get; set; }
        public bool Mine { get; set; }
        public bool Hidden { get; set; }
        public string? HiddenReason { get; set; }
        public bool FollowingAuthor { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public sealed class FeedPageDto
    {
        public List<FeedPostDto> Items { get; set; } = new();
        /// <summary>ES: Para pedir la siguiente página (before=...). Null si no hay más.</summary>
        public DateTime? NextBefore { get; set; }
    }

    public sealed class CreateFeedPostDto
    {
        public string Text { get; set; } = string.Empty;
        public string Audience { get; set; } = FeedAudiences.Followers;
        public Guid? TeamId { get; set; }
        /// <summary>ES: Hasta 4 imágenes como data URL (JPEG, PNG o WebP; máximo 3 MB cada una).</summary>
        public List<string>? Images { get; set; }
    }

    public sealed class UpdateFeedPostDto
    {
        public string? Text { get; set; }
        public string? Audience { get; set; }
        public Guid? TeamId { get; set; }
    }

    public sealed class ReactDto
    {
        /// <summary>ES: like | clap | strength | precision | fire. Null o vacío: quita la reacción.</summary>
        public string? Kind { get; set; }
    }

    public sealed class ReactResultDto
    {
        public string? MyReaction { get; set; }
        public int ReactionCount { get; set; }
        public Dictionary<string, int> Reactions { get; set; } = new();
    }

    public sealed class FeedCommentDto
    {
        public Guid CommentId { get; set; }
        public FeedAuthorDto Author { get; set; } = new();
        public string Text { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public bool Mine { get; set; }
        /// <summary>ES: Quien comentó o el autor de la publicación.</summary>
        public bool CanDelete { get; set; }
        public Dictionary<string, int> Reactions { get; set; } = new();
        public int ReactionCount { get; set; }
        public string? MyReaction { get; set; }
        /// <summary>ES: Comentario principal del hilo (null si es un comentario principal).</summary>
        public Guid? ParentCommentId { get; set; }
        public Guid? ReplyToUserId { get; set; }
        public string? ReplyToName { get; set; }
    }

    public sealed class PostFeedCommentDto
    {
        public string Text { get; set; } = string.Empty;
        /// <summary>ES: Comentario al que se responde (opcional).</summary>
        public Guid? ParentCommentId { get; set; }
    }

    public sealed class ReportFeedPostDto
    {
        public string Reason { get; set; } = "other";
        public string? Details { get; set; }
    }

    public sealed class FeedProfileDto
    {
        public FeedAuthorDto Author { get; set; } = new();
        public string? Location { get; set; }
        public int Followers { get; set; }
        public int Following { get; set; }
        public int Posts { get; set; }
        public bool IsFollowing { get; set; }
        public bool IsMe { get; set; }
    }

    public sealed class FeedPersonDto
    {
        public FeedAuthorDto Person { get; set; } = new();
        public int Followers { get; set; }
        public bool IsFollowing { get; set; }
        public bool FollowsMe { get; set; }
    }

    /// <summary>ES: Datos para crear una publicación: alcances disponibles y equipos del usuario.</summary>
    public sealed class FeedComposeOptionsDto
    {
        public string? CountryCode { get; set; }
        public string? CountryName { get; set; }
        public string? SubdivisionCode { get; set; }
        public string? SubdivisionName { get; set; }
        public int Followers { get; set; }
        public List<FeedTeamOptionDto> Teams { get; set; } = new();
    }

    public sealed class FeedTeamOptionDto
    {
        public Guid TeamId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Level { get; set; } = TeamLevels.Club;
        public int Members { get; set; }
    }

    public sealed class AdminFeedReportItemDto
    {
        public string ReporterName { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public string ReasonLabel { get; set; } = string.Empty;
        public string? Details { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public sealed class AdminFeedReportDto
    {
        public FeedPostDto Post { get; set; } = new();
        public int OpenReports { get; set; }
        public List<AdminFeedReportItemDto> Reports { get; set; } = new();
        public DateTime LastReportAt { get; set; }
    }

    public sealed class AdminFeedModerateDto
    {
        /// <summary>ES: hide | restore | dismiss.</summary>
        public string Action { get; set; } = "hide";
        public string? Reason { get; set; }
    }

    // ── Servicio ─────────────────────────────────────────────────────

    public interface IFeedService
    {
        Task<ResponseContract<FeedPageDto>> FeedAsync(Guid me, string? filter, Guid? teamId, Guid? authorId, DateTime? before, int limit, CancellationToken ct = default);
        Task<ResponseContract<FeedPostDto>> GetAsync(Guid me, Guid postId, CancellationToken ct = default);
        Task<ResponseContract<FeedComposeOptionsDto>> ComposeOptionsAsync(Guid me, CancellationToken ct = default);
        Task<ResponseContract<FeedPostDto>> CreateAsync(Guid me, CreateFeedPostDto dto, CancellationToken ct = default);
        Task<ResponseContract<FeedPostDto>> UpdateAsync(Guid me, Guid postId, UpdateFeedPostDto dto, CancellationToken ct = default);
        Task<ResponseContract<bool>> DeleteAsync(Guid me, Guid postId, bool isAdmin, CancellationToken ct = default);
        Task<(byte[] Data, string ContentType)?> ImageAsync(Guid imageId, CancellationToken ct = default);

        Task<ResponseContract<ReactResultDto>> ReactAsync(Guid me, Guid postId, string? kind, CancellationToken ct = default);
        Task<ResponseContract<List<FeedCommentDto>>> CommentsAsync(Guid me, Guid postId, CancellationToken ct = default);
        Task<ResponseContract<FeedCommentDto>> CommentAsync(Guid me, Guid postId, string text, Guid? parentCommentId, CancellationToken ct = default);
        Task<ResponseContract<bool>> DeleteCommentAsync(Guid me, Guid commentId, bool isAdmin, CancellationToken ct = default);
        Task<ResponseContract<ReactResultDto>> ReactCommentAsync(Guid me, Guid commentId, string? kind, CancellationToken ct = default);
        Task<ResponseContract<bool>> ReportAsync(Guid me, Guid postId, ReportFeedPostDto dto, CancellationToken ct = default);

        Task<ResponseContract<FeedProfileDto>> ProfileAsync(Guid me, Guid userId, CancellationToken ct = default);
        Task<ResponseContract<FeedProfileDto>> FollowAsync(Guid me, Guid userId, bool follow, CancellationToken ct = default);
        Task<ResponseContract<List<FeedPersonDto>>> PeopleAsync(Guid me, string? q, CancellationToken ct = default);
        Task<ResponseContract<List<FeedPersonDto>>> FollowListAsync(Guid me, Guid userId, bool followers, CancellationToken ct = default);

        Task<ResponseContract<List<AdminFeedReportDto>>> AdminReportsAsync(string? status, CancellationToken ct = default);
        Task<ResponseContract<FeedPostDto>> AdminModerateAsync(Guid adminId, Guid postId, AdminFeedModerateDto dto, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Feed de la comunidad. Quién ve una publicación según su alcance:
    /// global → todos; nacional → mismo país; regional → mismo departamento/estado; equipo → miembros y
    /// entrenadores del equipo; seguidores → quienes siguen al autor. Los seguidores también ven lo
    /// nacional y lo regional de quien siguen aunque vivan en otro lugar. El autor siempre ve lo suyo.
    /// </summary>
    public sealed class FeedService(ApplicationDbContext context, INotifier notifier, IGeoCatalog geo) : IFeedService
    {
        private const int MaxImages = 4;
        private const int MaxImageBytes = 3 * 1024 * 1024;
        private const int MaxText = 4000;
        public const string TargetPost = "feed-post";
        public const string TargetProfile = "feed-profile";

        private static DateTime Utc(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc);
        private static string Name(string? f, string? l) => $"{f} {l}".Trim();

        private static int LevelRank(string? level) => TeamLevels.Normalize(level) switch
        {
            TeamLevels.Federacion => 3,
            TeamLevels.Regional => 2,
            TeamLevels.Liga => 1,
            _ => 0,
        };

        /// <summary>ES: Contexto del lector: su país, región, equipos y a quién sigue.</summary>
        private sealed record Viewer(Guid Id, string? Country, string? Subdivision, List<Guid> Teams, List<Guid> Following);

        private async Task<Viewer> ViewerAsync(Guid me, CancellationToken ct)
        {
            var u = await context.Users.AsNoTracking().Where(x => x.UserId == me)
                .Select(x => new { x.CountryCode, x.SubdivisionCode }).FirstOrDefaultAsync(ct);
            var teams = await TeamsOfAsync(me, ct);
            var following = await context.UserFollows.AsNoTracking().Where(f => f.FollowerId == me)
                .Select(f => f.FollowedId).ToListAsync(ct);
            return new Viewer(me, Clean(u?.CountryCode), Clean(u?.SubdivisionCode), teams, following);
        }

        private static string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim().ToUpperInvariant();

        /// <summary>ES: Equipos activos donde el usuario es miembro o entrenador (dueño).</summary>
        private async Task<List<Guid>> TeamsOfAsync(Guid userId, CancellationToken ct)
        {
            var member = await context.TeamsUsers.AsNoTracking()
                .Where(tu => tu.UserId == userId && tu.Status)
                .Select(tu => tu.TeamId).ToListAsync(ct);
            var owner = await context.Teams.AsNoTracking()
                .Where(t => t.CoachId == userId && t.Status != false)
                .Select(t => t.TeamId).ToListAsync(ct);
            var ids = member.Concat(owner).Distinct().ToList();
            if (ids.Count == 0) return ids;
            return await context.Teams.AsNoTracking()
                .Where(t => ids.Contains(t.TeamId) && t.Status != false)
                .Select(t => t.TeamId).ToListAsync(ct);
        }

        /// <summary>ES: Publicaciones (no borradas) que el lector puede ver.</summary>
        private IQueryable<FeedPost> Visible(Viewer v, bool includeHidden = false)
        {
            var q = context.FeedPosts.AsNoTracking().Where(p => p.DeletedAt == null);
            if (!includeHidden) q = q.Where(p => p.HiddenAt == null || p.AuthorId == v.Id);
            var me = v.Id;
            var country = v.Country;
            var region = v.Subdivision;
            var teams = v.Teams;
            var following = v.Following;
            return q.Where(p =>
                p.AuthorId == me ||
                p.Audience == FeedAudiences.Global ||
                (p.Audience == FeedAudiences.National && ((country != null && p.CountryCode == country) || following.Contains(p.AuthorId))) ||
                (p.Audience == FeedAudiences.Regional && ((region != null && p.SubdivisionCode == region) || following.Contains(p.AuthorId))) ||
                (p.Audience == FeedAudiences.Team && p.TeamId != null && teams.Contains(p.TeamId.Value)) ||
                (p.Audience == FeedAudiences.Followers && following.Contains(p.AuthorId)));
        }

        private async Task<FeedPost?> VisiblePostAsync(Viewer v, Guid postId, CancellationToken ct) =>
            await Visible(v).FirstOrDefaultAsync(p => p.FeedPostId == postId, ct);

        // ── Autores ──

        private async Task<Dictionary<Guid, FeedAuthorDto>> AuthorsAsync(IEnumerable<Guid> ids, CancellationToken ct)
        {
            var list = ids.Distinct().ToList();
            var result = new Dictionary<Guid, FeedAuthorDto>();
            if (list.Count == 0) return result;

            var users = await context.Users.AsNoTracking().Where(u => list.Contains(u.UserId))
                .Select(u => new { u.UserId, u.FirstName, u.LastName, u.Image, u.VerifiedAt, u.Category })
                .ToListAsync(ct);
            var roles = await context.UserRoles.AsNoTracking().Where(r => list.Contains(r.UserId))
                .Select(r => new { r.UserId, r.RolId }).ToListAsync(ct);
            var members = await context.TeamsUsers.AsNoTracking().Where(tu => list.Contains(tu.UserId) && tu.Status)
                .Select(tu => new { tu.UserId, tu.TeamId }).ToListAsync(ct);
            var owned = await context.Teams.AsNoTracking().Where(t => list.Contains(t.CoachId) && t.Status != false)
                .Select(t => new { UserId = t.CoachId, t.TeamId }).ToListAsync(ct);
            var teamIds = members.Select(m => m.TeamId).Concat(owned.Select(o => o.TeamId)).Distinct().ToList();
            var teams = await context.Teams.AsNoTracking().Where(t => teamIds.Contains(t.TeamId) && t.Status != false)
                .Select(t => new { t.TeamId, t.NameTeam, t.Level }).ToDictionaryAsync(t => t.TeamId, ct);

            foreach (var u in users)
            {
                var r = roles.Where(x => x.UserId == u.UserId).Select(x => x.RolId).ToList();
                var role = r.Contains(RoleIds.Coach) ? "coach" : r.Contains(RoleIds.Athlete) ? "athlete" : r.Contains(RoleIds.Admin) ? "admin" : "athlete";
                var best = members.Where(m => m.UserId == u.UserId).Select(m => m.TeamId)
                    .Concat(owned.Where(o => o.UserId == u.UserId).Select(o => o.TeamId))
                    .Where(teams.ContainsKey).Select(id => teams[id])
                    .OrderByDescending(t => LevelRank(t.Level)).ThenBy(t => t.NameTeam)
                    .FirstOrDefault();
                result[u.UserId] = new FeedAuthorDto
                {
                    UserId = u.UserId,
                    Name = Name(u.FirstName, u.LastName),
                    Image = u.Image,
                    Verified = u.VerifiedAt != null,
                    Role = role,
                    Category = role == "athlete" ? u.Category : null,
                    TeamName = best?.NameTeam,
                    TeamLevel = best == null ? null : TeamLevels.Normalize(best.Level),
                };
            }
            foreach (var id in list.Where(id => !result.ContainsKey(id)))
                result[id] = new FeedAuthorDto { UserId = id, Name = "Usuario" };
            return result;
        }

        // ── Mapeo de publicaciones ──

        private async Task<List<FeedPostDto>> MapAsync(Viewer v, List<FeedPost> posts, CancellationToken ct)
        {
            if (posts.Count == 0) return new();
            var ids = posts.Select(p => p.FeedPostId).ToList();
            var authors = await AuthorsAsync(posts.Select(p => p.AuthorId), ct);
            var images = await context.FeedPostImages.AsNoTracking().Where(i => ids.Contains(i.FeedPostId))
                .OrderBy(i => i.Position)
                .Select(i => new { i.FeedPostImageId, i.FeedPostId }).ToListAsync(ct);
            var counts = await context.FeedReactions.AsNoTracking().Where(r => ids.Contains(r.FeedPostId))
                .GroupBy(r => new { r.FeedPostId, r.Kind })
                .Select(g => new { g.Key.FeedPostId, g.Key.Kind, N = g.Count() }).ToListAsync(ct);
            var mine = await context.FeedReactions.AsNoTracking().Where(r => ids.Contains(r.FeedPostId) && r.UserId == v.Id)
                .Select(r => new { r.FeedPostId, r.Kind }).ToListAsync(ct);
            var teamIds = posts.Where(p => p.TeamId != null).Select(p => p.TeamId!.Value).Distinct().ToList();
            var teamNames = await context.Teams.AsNoTracking().Where(t => teamIds.Contains(t.TeamId))
                .ToDictionaryAsync(t => t.TeamId, t => t.NameTeam ?? "Equipo", ct);
            var places = await PlaceNamesAsync(posts.Select(p => p.CountryCode).Concat(posts.Select(p => p.SubdivisionCode)), ct);

            return posts.Select(p =>
            {
                var reactions = counts.Where(c => c.FeedPostId == p.FeedPostId)
                    .OrderByDescending(c => c.N).ToDictionary(c => c.Kind, c => c.N);
                return new FeedPostDto
                {
                    PostId = p.FeedPostId,
                    Author = authors[p.AuthorId],
                    Text = p.Text,
                    Audience = p.Audience,
                    AudienceLabel = p.Audience switch
                    {
                        FeedAudiences.Global => "Global",
                        FeedAudiences.National => p.CountryCode != null && places.TryGetValue(p.CountryCode, out var c) ? c : "Nacional",
                        FeedAudiences.Regional => p.SubdivisionCode != null && places.TryGetValue(p.SubdivisionCode, out var s) ? s : "Regional",
                        FeedAudiences.Team => p.TeamId != null && teamNames.TryGetValue(p.TeamId.Value, out var t) ? t : "Equipo",
                        _ => "Seguidores",
                    },
                    TeamId = p.TeamId,
                    Images = images.Where(i => i.FeedPostId == p.FeedPostId)
                        .Select(i => new FeedImageDto { ImageId = i.FeedPostImageId, Url = $"/api/v1/feed/images/{i.FeedPostImageId}" })
                        .ToList(),
                    Reactions = reactions,
                    ReactionCount = reactions.Values.Sum(),
                    MyReaction = mine.FirstOrDefault(m => m.FeedPostId == p.FeedPostId)?.Kind,
                    CommentCount = p.CommentCount,
                    Mine = p.AuthorId == v.Id,
                    Hidden = p.HiddenAt != null,
                    HiddenReason = p.HiddenAt != null ? p.HiddenReason : null,
                    FollowingAuthor = v.Following.Contains(p.AuthorId),
                    CreatedAt = Utc(p.CreatedAt),
                    UpdatedAt = p.UpdatedAt is { } up ? Utc(up) : null,
                };
            }).ToList();
        }

        /// <summary>ES: Nombres de país y departamento desde el catálogo geográfico.</summary>
        private Task<Dictionary<string, string>> PlaceNamesAsync(IEnumerable<string?> codes, CancellationToken ct)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var code in codes.Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c!.Trim()).Distinct())
            {
                var name = code.Contains('-') ? geo.Subdivision(code)?.Name : geo.Country(code)?.Name;
                if (name != null) result[code] = name;
            }
            return Task.FromResult(result);
        }

        // ── Feed ──

        public async Task<ResponseContract<FeedPageDto>> FeedAsync(
            Guid me, string? filter, Guid? teamId, Guid? authorId, DateTime? before, int limit, CancellationToken ct = default)
        {
            var v = await ViewerAsync(me, ct);
            var q = Visible(v);
            switch ((filter ?? "all").Trim().ToLowerInvariant())
            {
                case "following":
                    var f = v.Following;
                    q = q.Where(p => f.Contains(p.AuthorId));
                    break;
                case "team":
                    var teams = teamId is { } t ? v.Teams.Where(x => x == t).ToList() : v.Teams;
                    q = q.Where(p => p.Audience == FeedAudiences.Team && p.TeamId != null && teams.Contains(p.TeamId.Value));
                    break;
                case "regional":
                    var r = v.Subdivision;
                    q = q.Where(p => p.Audience == FeedAudiences.Regional && r != null && p.SubdivisionCode == r);
                    break;
                case "national":
                    var c = v.Country;
                    q = q.Where(p => (p.Audience == FeedAudiences.National || p.Audience == FeedAudiences.Regional) && c != null && p.CountryCode == c);
                    break;
                case "global":
                    q = q.Where(p => p.Audience == FeedAudiences.Global);
                    break;
                case "mine":
                    q = q.Where(p => p.AuthorId == me);
                    break;
            }
            if (authorId is { } a) q = q.Where(p => p.AuthorId == a);
            if (before is { } b)
            {
                var bu = b.ToUniversalTime();
                q = q.Where(p => p.CreatedAt < bu);
            }
            var take = Math.Clamp(limit <= 0 ? 20 : limit, 1, 50);
            var posts = await q.OrderByDescending(p => p.CreatedAt).Take(take + 1).ToListAsync(ct);
            var more = posts.Count > take;
            if (more) posts = posts.Take(take).ToList();
            return ResponseContract<FeedPageDto>.Ok(new FeedPageDto
            {
                Items = await MapAsync(v, posts, ct),
                NextBefore = more ? Utc(posts[^1].CreatedAt) : null,
            });
        }

        public async Task<ResponseContract<FeedPostDto>> GetAsync(Guid me, Guid postId, CancellationToken ct = default)
        {
            var v = await ViewerAsync(me, ct);
            var p = await VisiblePostAsync(v, postId, ct);
            if (p == null) return ResponseContract<FeedPostDto>.NotFound("La publicación no existe o no puedes verla.");
            return ResponseContract<FeedPostDto>.Ok((await MapAsync(v, new() { p }, ct))[0]);
        }

        public async Task<ResponseContract<FeedComposeOptionsDto>> ComposeOptionsAsync(Guid me, CancellationToken ct = default)
        {
            var u = await context.Users.AsNoTracking().Where(x => x.UserId == me)
                .Select(x => new { x.CountryCode, x.SubdivisionCode, x.Country }).FirstOrDefaultAsync(ct);
            var country = Clean(u?.CountryCode);
            var region = Clean(u?.SubdivisionCode);
            var places = await PlaceNamesAsync(new[] { country, region }, ct);
            var teamIds = await TeamsOfAsync(me, ct);
            var teams = await context.Teams.AsNoTracking().Where(t => teamIds.Contains(t.TeamId))
                .Select(t => new { t.TeamId, t.NameTeam, t.Level, t.CoachId }).ToListAsync(ct);
            var members = await context.TeamsUsers.AsNoTracking().Where(tu => teamIds.Contains(tu.TeamId) && tu.Status)
                .GroupBy(tu => tu.TeamId).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct);
            return ResponseContract<FeedComposeOptionsDto>.Ok(new FeedComposeOptionsDto
            {
                CountryCode = country,
                CountryName = country != null && places.TryGetValue(country, out var cn) ? cn : (u?.Country ?? country),
                SubdivisionCode = region,
                SubdivisionName = region != null && places.TryGetValue(region, out var rn) ? rn : region,
                Followers = await context.UserFollows.CountAsync(f => f.FollowedId == me, ct),
                Teams = teams.OrderByDescending(t => LevelRank(t.Level)).ThenBy(t => t.NameTeam).Select(t => new FeedTeamOptionDto
                {
                    TeamId = t.TeamId,
                    Name = t.NameTeam ?? "Equipo",
                    Level = TeamLevels.Normalize(t.Level),
                    Members = (members.FirstOrDefault(m => m.Key == t.TeamId)?.N ?? 0) + 1,
                }).ToList(),
            });
        }

        // ── Crear, editar, borrar ──

        private static (byte[]? Bytes, string? Type, string? Error) DecodeImage(string? input)
        {
            if (string.IsNullOrWhiteSpace(input)) return (null, null, "Una de las imágenes está vacía.");
            var data = input.Trim();
            var comma = data.IndexOf(',');
            if (data.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && comma > 0) data = data[(comma + 1)..];
            byte[] bytes;
            try { bytes = Convert.FromBase64String(data); }
            catch { return (null, null, "Una de las imágenes no se pudo leer."); }
            if (bytes.Length > MaxImageBytes) return (null, null, "Cada imagen puede pesar máximo 3 MB.");
            string? type = null;
            if (bytes.Length > 3 && bytes[0] == 0xFF && bytes[1] == 0xD8) type = "image/jpeg";
            else if (bytes.Length > 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47) type = "image/png";
            else if (bytes.Length > 12 && bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x46
                     && bytes[8] == 0x57 && bytes[9] == 0x45 && bytes[10] == 0x42 && bytes[11] == 0x50) type = "image/webp";
            if (type == null) return (null, null, "Solo se permiten imágenes JPEG, PNG o WebP (los videos llegarán después).");
            return (bytes, type, null);
        }

        /// <summary>ES: Valida el alcance; devuelve el error para el usuario o null.</summary>
        private async Task<string?> CheckAudienceAsync(Guid me, string audience, Guid? teamId, string? country, string? region, CancellationToken ct)
        {
            switch (audience)
            {
                case FeedAudiences.National when country == null:
                    return "Para publicar a nivel nacional agrega tu país en tu perfil.";
                case FeedAudiences.Regional when region == null:
                    return "Para publicar a nivel regional agrega tu departamento o estado en tu perfil.";
                case FeedAudiences.Team:
                    if (teamId == null) return "Elige el equipo.";
                    var teams = await TeamsOfAsync(me, ct);
                    if (!teams.Contains(teamId.Value)) return "Solo puedes publicar en equipos a los que perteneces.";
                    break;
            }
            return null;
        }

        public async Task<ResponseContract<FeedPostDto>> CreateAsync(Guid me, CreateFeedPostDto dto, CancellationToken ct = default)
        {
            var text = (dto.Text ?? "").Trim();
            var images = dto.Images ?? new();
            if (text.Length == 0 && images.Count == 0) return ResponseContract<FeedPostDto>.Invalid("Escribe algo o agrega una imagen.");
            if (text.Length > MaxText) return ResponseContract<FeedPostDto>.Invalid($"El texto puede tener máximo {MaxText} caracteres.");
            if (images.Count > MaxImages) return ResponseContract<FeedPostDto>.Invalid($"Puedes subir máximo {MaxImages} imágenes.");
            var audience = FeedAudiences.Normalize(dto.Audience);
            if (audience == null) return ResponseContract<FeedPostDto>.Invalid("Elige quién puede ver la publicación.");

            var u = await context.Users.AsNoTracking().Where(x => x.UserId == me)
                .Select(x => new { x.CountryCode, x.SubdivisionCode }).FirstOrDefaultAsync(ct);
            if (u == null) return ResponseContract<FeedPostDto>.NotFound("Usuario no encontrado.");
            var country = Clean(u.CountryCode);
            var region = Clean(u.SubdivisionCode);
            var error = await CheckAudienceAsync(me, audience, dto.TeamId, country, region, ct);
            if (error != null) return ResponseContract<FeedPostDto>.Invalid(error);

            var now = DateTime.UtcNow;
            var post = new FeedPost
            {
                FeedPostId = Guid.NewGuid(),
                AuthorId = me,
                Text = text,
                Audience = audience,
                CountryCode = country,
                SubdivisionCode = region,
                TeamId = audience == FeedAudiences.Team ? dto.TeamId : null,
                CreatedAt = now,
            };
            var files = new List<FeedPostImage>();
            for (var i = 0; i < images.Count; i++)
            {
                var (bytes, type, err) = DecodeImage(images[i]);
                if (err != null) return ResponseContract<FeedPostDto>.Invalid(err);
                files.Add(new FeedPostImage
                {
                    FeedPostImageId = Guid.NewGuid(),
                    FeedPostId = post.FeedPostId,
                    Position = i,
                    ContentType = type!,
                    SizeBytes = bytes!.Length,
                    Data = bytes,
                    CreatedAt = now,
                });
            }
            context.FeedPosts.Add(post);
            context.FeedPostImages.AddRange(files);
            await context.SaveChangesAsync(ct);
            return await GetAsync(me, post.FeedPostId, ct);
        }

        public async Task<ResponseContract<FeedPostDto>> UpdateAsync(Guid me, Guid postId, UpdateFeedPostDto dto, CancellationToken ct = default)
        {
            var post = await context.FeedPosts.FirstOrDefaultAsync(p => p.FeedPostId == postId && p.DeletedAt == null, ct);
            if (post == null) return ResponseContract<FeedPostDto>.NotFound("La publicación no existe.");
            if (post.AuthorId != me) return ResponseContract<FeedPostDto>.Forbidden("Solo quien publicó puede editarla.");
            if (dto.Text != null)
            {
                var text = dto.Text.Trim();
                if (text.Length > MaxText) return ResponseContract<FeedPostDto>.Invalid($"El texto puede tener máximo {MaxText} caracteres.");
                var hasImages = await context.FeedPostImages.AnyAsync(i => i.FeedPostId == postId, ct);
                if (text.Length == 0 && !hasImages) return ResponseContract<FeedPostDto>.Invalid("La publicación no puede quedar vacía.");
                post.Text = text;
            }
            if (dto.Audience != null)
            {
                var audience = FeedAudiences.Normalize(dto.Audience);
                if (audience == null) return ResponseContract<FeedPostDto>.Invalid("Alcance no válido.");
                var error = await CheckAudienceAsync(me, audience, dto.TeamId, post.CountryCode, post.SubdivisionCode, ct);
                if (error != null) return ResponseContract<FeedPostDto>.Invalid(error);
                post.Audience = audience;
                post.TeamId = audience == FeedAudiences.Team ? dto.TeamId : null;
            }
            post.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            return await GetAsync(me, postId, ct);
        }

        public async Task<ResponseContract<bool>> DeleteAsync(Guid me, Guid postId, bool isAdmin, CancellationToken ct = default)
        {
            var post = await context.FeedPosts.FirstOrDefaultAsync(p => p.FeedPostId == postId && p.DeletedAt == null, ct);
            if (post == null) return ResponseContract<bool>.NotFound("La publicación no existe.");
            if (post.AuthorId != me && !isAdmin) return ResponseContract<bool>.Forbidden("Solo quien publicó puede borrarla.");
            post.DeletedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            // Las imágenes ocupan espacio: se borran de una vez.
            await context.FeedPostImages.Where(i => i.FeedPostId == postId).ExecuteDeleteAsync(ct);
            return ResponseContract<bool>.Ok(true, "Publicación eliminada");
        }

        public async Task<(byte[] Data, string ContentType)?> ImageAsync(Guid imageId, CancellationToken ct = default)
        {
            var img = await context.FeedPostImages.AsNoTracking().Where(i => i.FeedPostImageId == imageId)
                .Select(i => new { i.Data, i.ContentType }).FirstOrDefaultAsync(ct);
            return img == null ? null : (img.Data, img.ContentType);
        }

        // ── Reacciones y comentarios ──

        public async Task<ResponseContract<ReactResultDto>> ReactAsync(Guid me, Guid postId, string? kind, CancellationToken ct = default)
        {
            var v = await ViewerAsync(me, ct);
            var post = await VisiblePostAsync(v, postId, ct);
            if (post == null || post.HiddenAt != null) return ResponseContract<ReactResultDto>.NotFound("La publicación no existe o no puedes verla.");
            var k = FeedReactionKinds.Normalize(kind);
            if (!string.IsNullOrWhiteSpace(kind) && k == null) return ResponseContract<ReactResultDto>.Invalid("Reacción no válida.");

            var existing = await context.FeedReactions.FirstOrDefaultAsync(r => r.FeedPostId == postId && r.UserId == me, ct);
            var isNew = false;
            if (k == null)
            {
                if (existing != null) context.FeedReactions.Remove(existing);
            }
            else if (existing == null)
            {
                isNew = true;
                context.FeedReactions.Add(new FeedReaction
                {
                    FeedReactionId = Guid.NewGuid(), FeedPostId = postId, UserId = me, Kind = k, CreatedAt = DateTime.UtcNow,
                });
            }
            else existing.Kind = k;
            try
            {
                await context.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // Doble toque: la otra petición ya creó la reacción; se vuelve a leer.
                context.ChangeTracker.Clear();
                isNew = false;
            }

            var counts = await context.FeedReactions.AsNoTracking().Where(r => r.FeedPostId == postId)
                .GroupBy(r => r.Kind).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct);
            var total = counts.Sum(c => c.N);
            await context.FeedPosts.Where(p => p.FeedPostId == postId).ExecuteUpdateAsync(s => s.SetProperty(p => p.ReactionCount, total), ct);

            if (isNew && post.AuthorId != me)
            {
                var who = (await AuthorsAsync(new[] { me }, ct))[me].Name;
                try
                {
                    await notifier.NotifyAsync(post.AuthorId, me, NotificationKinds.General,
                        "Reaccionaron a tu publicación",
                        $"{who} reaccionó a tu publicación.",
                        postId, ct, $"{TargetPost}:{postId}");
                }
                catch { }
            }
            return ResponseContract<ReactResultDto>.Ok(new ReactResultDto
            {
                MyReaction = await context.FeedReactions.AsNoTracking()
                    .Where(r => r.FeedPostId == postId && r.UserId == me).Select(r => r.Kind).FirstOrDefaultAsync(ct),
                ReactionCount = total,
                Reactions = counts.OrderByDescending(c => c.N).ToDictionary(c => c.Key, c => c.N),
            });
        }

        public async Task<ResponseContract<List<FeedCommentDto>>> CommentsAsync(Guid me, Guid postId, CancellationToken ct = default)
        {
            var v = await ViewerAsync(me, ct);
            var post = await VisiblePostAsync(v, postId, ct);
            if (post == null) return ResponseContract<List<FeedCommentDto>>.NotFound("La publicación no existe o no puedes verla.");
            var rows = await context.FeedComments.AsNoTracking()
                .Where(c => c.FeedPostId == postId && c.DeletedAt == null)
                .OrderBy(c => c.CreatedAt).Take(500).ToListAsync(ct);
            var authors = await AuthorsAsync(rows.Select(r => r.AuthorId)
                .Concat(rows.Where(r => r.ReplyToUserId != null).Select(r => r.ReplyToUserId!.Value)), ct);
            var ids = rows.Select(r => r.FeedCommentId).ToList();
            var counts = await context.FeedCommentReactions.AsNoTracking().Where(r => ids.Contains(r.FeedCommentId))
                .GroupBy(r => new { r.FeedCommentId, r.Kind })
                .Select(g => new { g.Key.FeedCommentId, g.Key.Kind, N = g.Count() }).ToListAsync(ct);
            var mine = await context.FeedCommentReactions.AsNoTracking().Where(r => ids.Contains(r.FeedCommentId) && r.UserId == me)
                .Select(r => new { r.FeedCommentId, r.Kind }).ToListAsync(ct);
            return ResponseContract<List<FeedCommentDto>>.Ok(rows.Select(c =>
            {
                var reactions = counts.Where(x => x.FeedCommentId == c.FeedCommentId)
                    .OrderByDescending(x => x.N).ToDictionary(x => x.Kind, x => x.N);
                return new FeedCommentDto
                {
                    CommentId = c.FeedCommentId,
                    Author = authors[c.AuthorId],
                    Text = c.Text,
                    CreatedAt = Utc(c.CreatedAt),
                    Mine = c.AuthorId == me,
                    CanDelete = c.AuthorId == me || post.AuthorId == me,
                    Reactions = reactions,
                    ReactionCount = reactions.Values.Sum(),
                    MyReaction = mine.FirstOrDefault(m => m.FeedCommentId == c.FeedCommentId)?.Kind,
                    ParentCommentId = c.ParentCommentId,
                    ReplyToUserId = c.ReplyToUserId,
                    ReplyToName = c.ReplyToUserId is { } ru ? authors[ru].Name : null,
                };
            }).ToList());
        }

        public async Task<ResponseContract<FeedCommentDto>> CommentAsync(Guid me, Guid postId, string text, Guid? parentCommentId, CancellationToken ct = default)
        {
            var t = (text ?? "").Trim();
            if (t.Length == 0) return ResponseContract<FeedCommentDto>.Invalid("Escribe el comentario.");
            if (t.Length > 2000) return ResponseContract<FeedCommentDto>.Invalid("El comentario puede tener máximo 2000 caracteres.");
            var v = await ViewerAsync(me, ct);
            var post = await VisiblePostAsync(v, postId, ct);
            if (post == null || post.HiddenAt != null) return ResponseContract<FeedCommentDto>.NotFound("La publicación no existe o no puedes verla.");

            // Respuesta: cuelga del comentario principal del hilo (un solo nivel).
            FeedComment? parent = null;
            if (parentCommentId is { } pid)
            {
                parent = await context.FeedComments.AsNoTracking()
                    .FirstOrDefaultAsync(x => x.FeedCommentId == pid && x.FeedPostId == postId && x.DeletedAt == null, ct);
                if (parent == null) return ResponseContract<FeedCommentDto>.NotFound("El comentario al que respondes ya no existe.");
            }
            var c = new FeedComment
            {
                FeedCommentId = Guid.NewGuid(),
                FeedPostId = postId,
                AuthorId = me,
                ParentCommentId = parent == null ? null : (parent.ParentCommentId ?? parent.FeedCommentId),
                ReplyToUserId = parent?.AuthorId,
                Text = t,
                CreatedAt = DateTime.UtcNow,
            };
            context.FeedComments.Add(c);
            await context.SaveChangesAsync(ct);
            await RecountCommentsAsync(postId, ct);

            var people = await AuthorsAsync(parent == null ? new[] { me } : new[] { me, parent.AuthorId }, ct);
            var author = people[me];
            // Quien recibe la respuesta se entera aunque no sea el autor de la publicación.
            if (parent != null && parent.AuthorId != me)
            {
                try
                {
                    await notifier.NotifyAsync(parent.AuthorId, me, NotificationKinds.General,
                        "Respondieron tu comentario",
                        $"{author.Name}: {(t.Length > 120 ? t[..120] + "…" : t)}",
                        postId, ct, $"{TargetPost}:{postId}");
                }
                catch { }
            }
            if (post.AuthorId != me && post.AuthorId != parent?.AuthorId)
            {
                try
                {
                    await notifier.NotifyAsync(post.AuthorId, me, NotificationKinds.General,
                        "Nuevo comentario en tu publicación",
                        $"{author.Name}: {(t.Length > 120 ? t[..120] + "…" : t)}",
                        postId, ct, $"{TargetPost}:{postId}");
                }
                catch { }
            }
            return ResponseContract<FeedCommentDto>.Ok(new FeedCommentDto
            {
                CommentId = c.FeedCommentId, Author = author, Text = t, CreatedAt = Utc(c.CreatedAt), Mine = true, CanDelete = true,
                ParentCommentId = c.ParentCommentId,
                ReplyToUserId = c.ReplyToUserId,
                ReplyToName = parent == null ? null : people[parent.AuthorId].Name,
            });
        }

        private async Task RecountCommentsAsync(Guid postId, CancellationToken ct)
        {
            var n = await context.FeedComments.CountAsync(x => x.FeedPostId == postId && x.DeletedAt == null, ct);
            await context.FeedPosts.Where(p => p.FeedPostId == postId).ExecuteUpdateAsync(s => s.SetProperty(p => p.CommentCount, n), ct);
        }

        public async Task<ResponseContract<bool>> DeleteCommentAsync(Guid me, Guid commentId, bool isAdmin, CancellationToken ct = default)
        {
            var c = await context.FeedComments.FirstOrDefaultAsync(x => x.FeedCommentId == commentId && x.DeletedAt == null, ct);
            if (c == null) return ResponseContract<bool>.NotFound("El comentario no existe.");
            var postAuthor = await context.FeedPosts.Where(p => p.FeedPostId == c.FeedPostId).Select(p => p.AuthorId).FirstOrDefaultAsync(ct);
            if (c.AuthorId != me && postAuthor != me && !isAdmin)
                return ResponseContract<bool>.Forbidden("Solo quien comentó o el autor de la publicación pueden borrarlo.");
            var now = DateTime.UtcNow;
            c.DeletedAt = now;
            await context.SaveChangesAsync(ct);
            // Al borrar un comentario principal se van también sus respuestas.
            if (c.ParentCommentId == null)
            {
                await context.FeedComments.Where(x => x.ParentCommentId == commentId && x.DeletedAt == null)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.DeletedAt, (DateTime?)now), ct);
            }
            await RecountCommentsAsync(c.FeedPostId, ct);
            return ResponseContract<bool>.Ok(true, "Comentario eliminado");
        }

        public async Task<ResponseContract<ReactResultDto>> ReactCommentAsync(Guid me, Guid commentId, string? kind, CancellationToken ct = default)
        {
            var comment = await context.FeedComments.AsNoTracking()
                .FirstOrDefaultAsync(c => c.FeedCommentId == commentId && c.DeletedAt == null, ct);
            if (comment == null) return ResponseContract<ReactResultDto>.NotFound("El comentario no existe.");
            var v = await ViewerAsync(me, ct);
            var post = await VisiblePostAsync(v, comment.FeedPostId, ct);
            if (post == null || post.HiddenAt != null) return ResponseContract<ReactResultDto>.NotFound("La publicación no existe o no puedes verla.");
            var k = FeedReactionKinds.Normalize(kind);
            if (!string.IsNullOrWhiteSpace(kind) && k == null) return ResponseContract<ReactResultDto>.Invalid("Reacción no válida.");

            var existing = await context.FeedCommentReactions.FirstOrDefaultAsync(r => r.FeedCommentId == commentId && r.UserId == me, ct);
            var isNew = false;
            if (k == null)
            {
                if (existing != null) context.FeedCommentReactions.Remove(existing);
            }
            else if (existing == null)
            {
                isNew = true;
                context.FeedCommentReactions.Add(new FeedCommentReaction
                {
                    FeedCommentReactionId = Guid.NewGuid(), FeedCommentId = commentId, UserId = me, Kind = k, CreatedAt = DateTime.UtcNow,
                });
            }
            else existing.Kind = k;
            try
            {
                await context.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // Doble toque: la otra petición ya creó la reacción; se vuelve a leer.
                context.ChangeTracker.Clear();
                isNew = false;
            }

            var counts = await context.FeedCommentReactions.AsNoTracking().Where(r => r.FeedCommentId == commentId)
                .GroupBy(r => r.Kind).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct);
            var my = await context.FeedCommentReactions.AsNoTracking()
                .Where(r => r.FeedCommentId == commentId && r.UserId == me).Select(r => r.Kind).FirstOrDefaultAsync(ct);

            if (isNew && comment.AuthorId != me)
            {
                var who = (await AuthorsAsync(new[] { me }, ct))[me].Name;
                try
                {
                    await notifier.NotifyAsync(comment.AuthorId, me, NotificationKinds.General,
                        "Reaccionaron a tu comentario",
                        $"{who} reaccionó a tu comentario: {(comment.Text.Length > 80 ? comment.Text[..80] + "…" : comment.Text)}",
                        comment.FeedPostId, ct, $"{TargetPost}:{comment.FeedPostId}");
                }
                catch { }
            }
            return ResponseContract<ReactResultDto>.Ok(new ReactResultDto
            {
                MyReaction = my,
                ReactionCount = counts.Sum(c => c.N),
                Reactions = counts.OrderByDescending(c => c.N).ToDictionary(c => c.Key, c => c.N),
            });
        }

        public async Task<ResponseContract<bool>> ReportAsync(Guid me, Guid postId, ReportFeedPostDto dto, CancellationToken ct = default)
        {
            var v = await ViewerAsync(me, ct);
            var post = await VisiblePostAsync(v, postId, ct);
            if (post == null) return ResponseContract<bool>.NotFound("La publicación no existe o no puedes verla.");
            if (post.AuthorId == me) return ResponseContract<bool>.Invalid("No puedes reportar tu propia publicación.");
            var reason = FeedReportReasons.All.Contains((dto.Reason ?? "").Trim().ToLowerInvariant()) ? dto.Reason!.Trim().ToLowerInvariant() : "other";
            var details = string.IsNullOrWhiteSpace(dto.Details) ? null : dto.Details.Trim();
            if (details?.Length > 500) details = details[..500];

            var open = await context.FeedReports.FirstOrDefaultAsync(r => r.FeedPostId == postId && r.ReporterId == me && r.Status == "open", ct);
            if (open != null)
            {
                open.Reason = reason;
                open.Details = details;
            }
            else
            {
                context.FeedReports.Add(new FeedReport
                {
                    FeedReportId = Guid.NewGuid(), FeedPostId = postId, ReporterId = me, Reason = reason, Details = details,
                    Status = "open", CreatedAt = DateTime.UtcNow,
                });
            }
            await context.SaveChangesAsync(ct);
            var n = await context.FeedReports.CountAsync(r => r.FeedPostId == postId && r.Status == "open", ct);
            await context.FeedPosts.Where(p => p.FeedPostId == postId).ExecuteUpdateAsync(s => s.SetProperty(p => p.ReportCount, n), ct);
            return ResponseContract<bool>.Ok(true, "Gracias. El equipo de Boccia Coaching revisará la publicación.");
        }

        // ── Perfiles y seguidores ──

        public async Task<ResponseContract<FeedProfileDto>> ProfileAsync(Guid me, Guid userId, CancellationToken ct = default)
        {
            var u = await context.Users.AsNoTracking().Where(x => x.UserId == userId)
                .Select(x => new { x.City, x.Country, x.SubdivisionCode, x.CountryCode }).FirstOrDefaultAsync(ct);
            if (u == null) return ResponseContract<FeedProfileDto>.NotFound("El usuario no existe.");
            var author = (await AuthorsAsync(new[] { userId }, ct))[userId];
            var v = await ViewerAsync(me, ct);
            var places = await PlaceNamesAsync(new[] { u.SubdivisionCode, u.CountryCode }, ct);
            var region = u.SubdivisionCode != null && places.TryGetValue(u.SubdivisionCode, out var rn) ? rn : null;
            var country = u.CountryCode != null && places.TryGetValue(u.CountryCode, out var cn) ? cn : u.Country;
            var location = string.Join(", ", new[] { u.City, region, country }.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct());
            return ResponseContract<FeedProfileDto>.Ok(new FeedProfileDto
            {
                Author = author,
                Location = location.Length == 0 ? null : location,
                Followers = await context.UserFollows.CountAsync(f => f.FollowedId == userId, ct),
                Following = await context.UserFollows.CountAsync(f => f.FollowerId == userId, ct),
                Posts = await Visible(v).CountAsync(p => p.AuthorId == userId, ct),
                IsFollowing = v.Following.Contains(userId),
                IsMe = userId == me,
            });
        }

        public async Task<ResponseContract<FeedProfileDto>> FollowAsync(Guid me, Guid userId, bool follow, CancellationToken ct = default)
        {
            if (userId == me) return ResponseContract<FeedProfileDto>.Invalid("No puedes seguirte a ti mismo.");
            if (!await context.Users.AnyAsync(u => u.UserId == userId, ct)) return ResponseContract<FeedProfileDto>.NotFound("El usuario no existe.");
            var existing = await context.UserFollows.FirstOrDefaultAsync(f => f.FollowerId == me && f.FollowedId == userId, ct);
            if (follow && existing == null)
            {
                context.UserFollows.Add(new UserFollow { UserFollowId = Guid.NewGuid(), FollowerId = me, FollowedId = userId, CreatedAt = DateTime.UtcNow });
                await context.SaveChangesAsync(ct);
                var who = (await AuthorsAsync(new[] { me }, ct))[me].Name;
                try
                {
                    await notifier.NotifyAsync(userId, me, NotificationKinds.General,
                        "Tienes un nuevo seguidor", $"{who} empezó a seguirte.", me, ct, $"{TargetProfile}:{me}");
                }
                catch { }
            }
            else if (!follow && existing != null)
            {
                context.UserFollows.Remove(existing);
                await context.SaveChangesAsync(ct);
            }
            return await ProfileAsync(me, userId, ct);
        }

        private async Task<List<FeedPersonDto>> PeopleOfAsync(Guid me, List<Guid> ids, CancellationToken ct)
        {
            if (ids.Count == 0) return new();
            var authors = await AuthorsAsync(ids, ct);
            var followers = await context.UserFollows.AsNoTracking().Where(f => ids.Contains(f.FollowedId))
                .GroupBy(f => f.FollowedId).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct);
            var mine = await context.UserFollows.AsNoTracking().Where(f => f.FollowerId == me && ids.Contains(f.FollowedId))
                .Select(f => f.FollowedId).ToListAsync(ct);
            var back = await context.UserFollows.AsNoTracking().Where(f => f.FollowedId == me && ids.Contains(f.FollowerId))
                .Select(f => f.FollowerId).ToListAsync(ct);
            return ids.Select(id => new FeedPersonDto
            {
                Person = authors[id],
                Followers = followers.FirstOrDefault(x => x.Key == id)?.N ?? 0,
                IsFollowing = mine.Contains(id),
                FollowsMe = back.Contains(id),
            }).ToList();
        }

        /// <summary>ES: Búsqueda por nombre; sin texto, sugerencias (compañeros de equipo, misma región y verificados).</summary>
        public async Task<ResponseContract<List<FeedPersonDto>>> PeopleAsync(Guid me, string? q, CancellationToken ct = default)
        {
            var text = (q ?? "").Trim();
            List<Guid> ids;
            if (text.Length >= 2)
            {
                var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(3).ToList();
                var query = context.Users.AsNoTracking().Where(u => u.UserId != me);
                foreach (var p in parts)
                {
                    var term = p;
                    query = query.Where(u => (u.FirstName ?? "").Contains(term) || (u.LastName ?? "").Contains(term));
                }
                ids = await query.OrderByDescending(u => u.VerifiedAt != null).ThenBy(u => u.FirstName)
                    .Select(u => u.UserId).Take(30).ToListAsync(ct);
            }
            else
            {
                var v = await ViewerAsync(me, ct);
                var following = v.Following;
                var teams = v.Teams;
                var mates = await context.TeamsUsers.AsNoTracking().Where(tu => teams.Contains(tu.TeamId) && tu.Status && tu.UserId != me)
                    .Select(tu => tu.UserId).Distinct().Take(40).ToListAsync(ct);
                var coaches = await context.Teams.AsNoTracking().Where(t => teams.Contains(t.TeamId) && t.CoachId != me)
                    .Select(t => t.CoachId).Distinct().ToListAsync(ct);
                var region = v.Subdivision;
                var near = region == null ? new List<Guid>() : await context.Users.AsNoTracking()
                    .Where(u => u.UserId != me && u.SubdivisionCode == region)
                    .OrderByDescending(u => u.VerifiedAt != null).Select(u => u.UserId).Take(20).ToListAsync(ct);
                var verified = await context.Users.AsNoTracking().Where(u => u.UserId != me && u.VerifiedAt != null)
                    .OrderByDescending(u => u.VerifiedAt).Select(u => u.UserId).Take(20).ToListAsync(ct);
                ids = coaches.Concat(mates).Concat(near).Concat(verified)
                    .Where(id => !following.Contains(id)).Distinct().Take(12).ToList();
            }
            return ResponseContract<List<FeedPersonDto>>.Ok(await PeopleOfAsync(me, ids, ct));
        }

        public async Task<ResponseContract<List<FeedPersonDto>>> FollowListAsync(Guid me, Guid userId, bool followers, CancellationToken ct = default)
        {
            var ids = followers
                ? await context.UserFollows.AsNoTracking().Where(f => f.FollowedId == userId).OrderByDescending(f => f.CreatedAt).Select(f => f.FollowerId).Take(300).ToListAsync(ct)
                : await context.UserFollows.AsNoTracking().Where(f => f.FollowerId == userId).OrderByDescending(f => f.CreatedAt).Select(f => f.FollowedId).Take(300).ToListAsync(ct);
            return ResponseContract<List<FeedPersonDto>>.Ok(await PeopleOfAsync(me, ids, ct));
        }

        // ── Back office ──

        public async Task<ResponseContract<List<AdminFeedReportDto>>> AdminReportsAsync(string? status, CancellationToken ct = default)
        {
            var st = (status ?? "open").Trim().ToLowerInvariant();
            var reports = context.FeedReports.AsNoTracking();
            reports = st switch
            {
                "hidden" => reports.Where(r => context.FeedPosts.Any(p => p.FeedPostId == r.FeedPostId && p.HiddenAt != null && p.DeletedAt == null)),
                "all" => reports,
                _ => reports.Where(r => r.Status == "open"),
            };
            var rows = await reports.OrderByDescending(r => r.CreatedAt).Take(500).ToListAsync(ct);
            var postIds = rows.Select(r => r.FeedPostId).Distinct().ToList();
            var posts = await context.FeedPosts.AsNoTracking().Where(p => postIds.Contains(p.FeedPostId) && p.DeletedAt == null).ToListAsync(ct);
            var admin = new Viewer(Guid.Empty, null, null, new(), new());
            var mapped = (await MapAsync(admin, posts, ct)).ToDictionary(p => p.PostId);
            var reporters = await AuthorsAsync(rows.Select(r => r.ReporterId), ct);
            var openCounts = await context.FeedReports.AsNoTracking().Where(r => postIds.Contains(r.FeedPostId) && r.Status == "open")
                .GroupBy(r => r.FeedPostId).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct);

            var list = rows.GroupBy(r => r.FeedPostId).Where(g => mapped.ContainsKey(g.Key)).Select(g => new AdminFeedReportDto
            {
                Post = mapped[g.Key],
                OpenReports = openCounts.FirstOrDefault(x => x.Key == g.Key)?.N ?? 0,
                LastReportAt = Utc(g.Max(r => r.CreatedAt)),
                Reports = g.OrderByDescending(r => r.CreatedAt).Select(r => new AdminFeedReportItemDto
                {
                    ReporterName = reporters[r.ReporterId].Name,
                    Reason = r.Reason,
                    ReasonLabel = FeedReportReasons.Label(r.Reason),
                    Details = r.Details,
                    CreatedAt = Utc(r.CreatedAt),
                }).ToList(),
            }).OrderByDescending(x => x.OpenReports).ThenByDescending(x => x.LastReportAt).ToList();
            return ResponseContract<List<AdminFeedReportDto>>.Ok(list);
        }

        public async Task<ResponseContract<FeedPostDto>> AdminModerateAsync(Guid adminId, Guid postId, AdminFeedModerateDto dto, CancellationToken ct = default)
        {
            var post = await context.FeedPosts.FirstOrDefaultAsync(p => p.FeedPostId == postId && p.DeletedAt == null, ct);
            if (post == null) return ResponseContract<FeedPostDto>.NotFound("La publicación no existe.");
            var now = DateTime.UtcNow;
            var action = (dto.Action ?? "").Trim().ToLowerInvariant();
            string reportStatus;
            switch (action)
            {
                case "hide":
                    post.HiddenAt = now;
                    post.HiddenReason = string.IsNullOrWhiteSpace(dto.Reason) ? "Incumple las normas de la comunidad." : dto.Reason.Trim()[..Math.Min(dto.Reason.Trim().Length, 300)];
                    reportStatus = "actioned";
                    break;
                case "restore":
                    post.HiddenAt = null;
                    post.HiddenReason = null;
                    reportStatus = "dismissed";
                    break;
                case "dismiss":
                    reportStatus = "dismissed";
                    break;
                default:
                    return ResponseContract<FeedPostDto>.Invalid("Acción no válida (hide, restore o dismiss).");
            }
            await context.SaveChangesAsync(ct);
            await context.FeedReports.Where(r => r.FeedPostId == postId && r.Status == "open")
                .ExecuteUpdateAsync(s => s
                    .SetProperty(r => r.Status, reportStatus)
                    .SetProperty(r => r.ResolvedById, (Guid?)adminId)
                    .SetProperty(r => r.ResolvedAt, (DateTime?)now), ct);
            await context.FeedPosts.Where(p => p.FeedPostId == postId).ExecuteUpdateAsync(s => s.SetProperty(p => p.ReportCount, 0), ct);

            if (action == "hide")
            {
                try
                {
                    await notifier.NotifyAsync(post.AuthorId, adminId, NotificationKinds.General,
                        "Ocultamos una de tus publicaciones",
                        $"Motivo: {post.HiddenReason} Solo tú puedes verla.",
                        postId, ct, $"{TargetPost}:{postId}");
                }
                catch { }
            }
            var admin = new Viewer(adminId, null, null, new(), new());
            return ResponseContract<FeedPostDto>.Ok((await MapAsync(admin, new() { post }, ct))[0]);
        }
    }
}
