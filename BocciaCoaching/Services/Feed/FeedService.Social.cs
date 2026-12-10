using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Feed
{
    // ── Texto: etiquetas (#) y menciones (@) ─────────────────────────

    /// <summary>
    /// ES: Reglas de texto de la comunidad. La app usa las mismas para pintar los enlaces:
    /// una etiqueta es "#" seguido de 2 a 50 letras, números o "_" (no solo números); una mención es
    /// "@" seguido del nombre completo de la persona tal como quedó guardado.
    /// </summary>
    public static class FeedText
    {
        public const int MaxTagsPerPost = 10;
        public const int MaxMentions = 20;

        private static readonly Regex TagRegex = new(
            @"(?<![\p{L}\p{N}_&/#])#([\p{L}\p{N}_]{2,50})(?![\p{L}\p{N}_])",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>
        /// ES: Clave de una etiqueta: sin "#", en minúsculas y sin tildes ("#SelecciónAntioquia" → "seleccionantioquia").
        /// Devuelve "" si no hay una etiqueta válida al inicio del texto.
        /// </summary>
        public static string Key(string? raw)
        {
            var text = (raw ?? string.Empty).Trim().TrimStart('#');
            var sb = new StringBuilder(text.Length);
            foreach (var ch in text.Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
                if (!char.IsLetterOrDigit(ch) && ch != '_') break;
                sb.Append(char.ToLowerInvariant(ch));
                if (sb.Length == 50) break;
            }
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }

        /// <summary>ES: Etiquetas del texto, sin repetir (por clave), en el orden en que aparecen.</summary>
        public static List<(string Key, string Display)> Tags(string? text, int max = MaxTagsPerPost)
        {
            var result = new List<(string Key, string Display)>();
            if (string.IsNullOrEmpty(text) || !text.Contains('#')) return result;
            foreach (Match m in TagRegex.Matches(text))
            {
                var display = m.Groups[1].Value;
                if (display.All(char.IsDigit)) continue;
                var key = Key(display);
                if (key.Length < 2 || result.Any(r => r.Key == key)) continue;
                result.Add((key, display));
                if (result.Count >= max) break;
            }
            return result;
        }

        /// <summary>ES: El texto contiene "@{name}" como mención completa (no como inicio de otro nombre).</summary>
        public static bool HasMention(string? text, string? name)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrWhiteSpace(name)) return false;
            var needle = "@" + name.Trim();
            var from = 0;
            while (from < text.Length)
            {
                var i = text.IndexOf(needle, from, StringComparison.OrdinalIgnoreCase);
                if (i < 0) return false;
                var end = i + needle.Length;
                if (end >= text.Length || !char.IsLetterOrDigit(text[end])) return true;
                from = i + 1;
            }
            return false;
        }

        public static string Excerpt(string? text, int max = 120)
        {
            var t = (text ?? string.Empty).Trim();
            return t.Length > max ? t[..max] + "…" : t;
        }
    }

    // ── DTOs ─────────────────────────────────────────────────────────

    public sealed class FeedTagDto
    {
        /// <summary>ES: Como se muestra, sin "#": "SelecciónAntioquia".</summary>
        public string Tag { get; set; } = string.Empty;
        /// <summary>ES: Clave para filtrar el feed (?tag=).</summary>
        public string Key { get; set; } = string.Empty;
        /// <summary>ES: Publicaciones con la etiqueta que puede ver quien consulta.</summary>
        public int Posts { get; set; }
        /// <summary>ES: De esas, las de los últimos 7 días.</summary>
        public int Week { get; set; }
    }

    public sealed class FeedSearchDto
    {
        public string Query { get; set; } = string.Empty;
        public List<FeedTagDto> Tags { get; set; } = new();
        public List<FeedPersonDto> People { get; set; } = new();
        public List<FeedPostDto> Posts { get; set; } = new();
        /// <summary>ES: Para pedir más publicaciones (before=...). Null si no hay más.</summary>
        public DateTime? NextBefore { get; set; }
    }

    public sealed class FeedBlockedDto
    {
        public FeedAuthorDto Person { get; set; } = new();
        public DateTime BlockedAt { get; set; }
    }

    /// <summary>ES: Comentario en la cola de moderación.</summary>
    public sealed class AdminFeedCommentDto
    {
        public Guid CommentId { get; set; }
        public Guid PostId { get; set; }
        public FeedAuthorDto Author { get; set; } = new();
        public string Text { get; set; } = string.Empty;
        public bool IsReply { get; set; }
        public DateTime CreatedAt { get; set; }
        public string PostAuthorName { get; set; } = string.Empty;
        public string PostExcerpt { get; set; } = string.Empty;
        public int OpenReports { get; set; }
        public List<AdminFeedReportItemDto> Reports { get; set; } = new();
        public bool Hidden { get; set; }
        public string? HiddenReason { get; set; }
        public DateTime? HiddenAt { get; set; }
    }

    // ── Servicio ─────────────────────────────────────────────────────

    public sealed partial class FeedService
    {
        // ── Ayudas ──

        private static List<FeedPostTag> TagRows(Guid postId, string text, DateTime now) =>
            FeedText.Tags(text).Select(tag => new FeedPostTag
            {
                FeedPostTagId = Guid.NewGuid(),
                FeedPostId = postId,
                Tag = tag.Key,
                Display = tag.Display,
                CreatedAt = now,
            }).ToList();

        /// <summary>
        /// ES: Menciones válidas: usuarios que existen, que no están bloqueados en ningún sentido y cuyo
        /// "@Nombre" aparece en el texto. No incluye a quien escribe.
        /// </summary>
        private async Task<List<FeedMention>> BuildMentionsAsync(
            Viewer v, string text, List<Guid>? userIds, Guid postId, Guid? commentId, CancellationToken ct)
        {
            if (userIds == null || userIds.Count == 0 || !text.Contains('@')) return new();
            var wanted = userIds.Where(id => id != v.Id && !v.Hidden.Contains(id)).Distinct().Take(FeedText.MaxMentions).ToList();
            if (wanted.Count == 0) return new();
            var users = await context.Users.AsNoTracking().Where(u => wanted.Contains(u.UserId) && u.DeletedAt == null)
                .Select(u => new { u.UserId, u.FirstName, u.LastName }).ToListAsync(ct);
            var now = DateTime.UtcNow;
            var result = new List<FeedMention>();
            foreach (var u in users)
            {
                var name = Name(u.FirstName, u.LastName);
                if (name.Length == 0 || name.Length > 120 || !FeedText.HasMention(text, name)) continue;
                result.Add(new FeedMention
                {
                    FeedMentionId = Guid.NewGuid(),
                    FeedPostId = postId,
                    FeedCommentId = commentId,
                    UserId = u.UserId,
                    Name = name,
                    CreatedAt = now,
                });
            }
            return result;
        }

        /// <summary>ES: Avisa a los mencionados que pueden ver la publicación (un equipo o solo seguidores la limitan).</summary>
        private async Task NotifyMentionsAsync(
            Guid me, FeedPost post, IEnumerable<Guid> userIds, bool inComment, string text, CancellationToken ct)
        {
            var ids = userIds.Where(id => id != me).Distinct().ToList();
            if (ids.Count == 0) return;
            try
            {
                var who = (await AuthorsAsync(new[] { me }, ct))[me].Name;
                foreach (var id in ids)
                {
                    var reader = await ViewerAsync(id, ct);
                    if (await VisiblePostAsync(reader, post.FeedPostId, ct) == null) continue;
                    await notifier.NotifyAsync(id, me, NotificationKinds.General,
                        inComment ? "Te mencionaron en un comentario" : "Te mencionaron en una publicación",
                        $"{who}: {FeedText.Excerpt(text)}",
                        post.FeedPostId, ct, $"{TargetPost}:{post.FeedPostId}");
                }
            }
            catch { }
        }

        /// <summary>ES: Administradores y moderadores: no se pueden bloquear.</summary>
        private Task<bool> IsStaffAsync(Guid userId, CancellationToken ct) =>
            context.UserRoles.AsNoTracking().AnyAsync(r => r.UserId == userId &&
                (r.RolId == RoleIds.Admin || r.RolId == RoleIds.Moderator), ct);

        /// <summary>ES: Personas con bloqueo en cualquier sentido respecto de <paramref name="me"/>.</summary>
        private async Task<List<Guid>> HiddenIdsAsync(Guid me, CancellationToken ct)
        {
            var blocks = await context.UserBlocks.AsNoTracking().Where(b => b.BlockerId == me || b.BlockedId == me)
                .Select(b => new { b.BlockerId, b.BlockedId }).ToListAsync(ct);
            return blocks.Select(b => b.BlockerId == me ? b.BlockedId : b.BlockerId).Distinct().ToList();
        }

        /// <summary>ES: Búsqueda de personas por nombre (cada palabra debe estar en el nombre o el apellido).</summary>
        private async Task<List<Guid>> SearchPeopleAsync(Guid me, string text, List<Guid> hidden, int take, CancellationToken ct)
        {
            var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(3).ToList();
            if (parts.Count == 0) return new();
            var query = context.Users.AsNoTracking().Where(u => u.UserId != me && u.DeletedAt == null);
            if (hidden.Count > 0) query = query.Where(u => !hidden.Contains(u.UserId));
            foreach (var part in parts)
            {
                var term = part;
                query = query.Where(u => (u.FirstName ?? "").Contains(term) || (u.LastName ?? "").Contains(term));
            }
            return await query.OrderByDescending(u => u.VerifiedAt != null).ThenBy(u => u.FirstName)
                .Select(u => u.UserId).Take(take).ToListAsync(ct);
        }

        // ── Guardados ──

        public async Task<ResponseContract<bool>> SaveAsync(Guid me, Guid postId, bool save, CancellationToken ct = default)
        {
            if (!save)
            {
                await context.FeedSavedPosts.Where(x => x.UserId == me && x.FeedPostId == postId).ExecuteDeleteAsync(ct);
                return ResponseContract<bool>.Ok(false, "La quitamos de tus guardados");
            }
            var v = await ViewerAsync(me, ct);
            if (await VisiblePostAsync(v, postId, ct) == null)
                return ResponseContract<bool>.NotFound("La publicación no existe o no puedes verla.");
            if (!await context.FeedSavedPosts.AnyAsync(x => x.UserId == me && x.FeedPostId == postId, ct))
            {
                context.FeedSavedPosts.Add(new FeedSavedPost
                {
                    FeedSavedPostId = Guid.NewGuid(), UserId = me, FeedPostId = postId, CreatedAt = DateTime.UtcNow,
                });
                try
                {
                    await context.SaveChangesAsync(ct);
                }
                catch (DbUpdateException)
                {
                    // Doble toque: la otra petición ya la guardó.
                    context.ChangeTracker.Clear();
                }
            }
            return ResponseContract<bool>.Ok(true, "Publicación guardada");
        }

        // ── Bloqueos ──

        public async Task<ResponseContract<bool>> BlockAsync(Guid me, Guid userId, bool block, CancellationToken ct = default)
        {
            if (userId == me) return ResponseContract<bool>.Invalid("No puedes bloquearte a ti mismo.");
            if (!block)
            {
                await context.UserBlocks.Where(b => b.BlockerId == me && b.BlockedId == userId).ExecuteDeleteAsync(ct);
                return ResponseContract<bool>.Ok(false, "Usuario desbloqueado");
            }
            if (!await context.Users.AnyAsync(u => u.UserId == userId, ct))
                return ResponseContract<bool>.NotFound("El usuario no existe.");
            if (await IsStaffAsync(userId, ct))
                return ResponseContract<bool>.Invalid("No se puede bloquear a quienes moderan la comunidad. Si hay un problema, repórtalo.");
            if (!await context.UserBlocks.AnyAsync(b => b.BlockerId == me && b.BlockedId == userId, ct))
            {
                context.UserBlocks.Add(new UserBlock
                {
                    UserBlockId = Guid.NewGuid(), BlockerId = me, BlockedId = userId, CreatedAt = DateTime.UtcNow,
                });
                try
                {
                    await context.SaveChangesAsync(ct);
                }
                catch (DbUpdateException)
                {
                    context.ChangeTracker.Clear();
                }
            }
            // Dejan de seguirse mutuamente.
            await context.UserFollows
                .Where(f => (f.FollowerId == me && f.FollowedId == userId) || (f.FollowerId == userId && f.FollowedId == me))
                .ExecuteDeleteAsync(ct);
            return ResponseContract<bool>.Ok(true, "Usuario bloqueado. Ya no verás sus publicaciones ni sus comentarios.");
        }

        public async Task<ResponseContract<List<FeedBlockedDto>>> BlockedAsync(Guid me, CancellationToken ct = default)
        {
            var rows = await context.UserBlocks.AsNoTracking().Where(b => b.BlockerId == me)
                .OrderByDescending(b => b.CreatedAt).Select(b => new { b.BlockedId, b.CreatedAt }).Take(500).ToListAsync(ct);
            var people = await AuthorsAsync(rows.Select(r => r.BlockedId), ct);
            return ResponseContract<List<FeedBlockedDto>>.Ok(rows.Select(r => new FeedBlockedDto
            {
                Person = people[r.BlockedId],
                BlockedAt = Utc(r.CreatedAt),
            }).ToList());
        }

        // ── Etiquetas ──

        /// <summary>ES: Conteos de las etiquetas indicadas entre lo que el lector puede ver, en el orden recibido.</summary>
        private async Task<List<FeedTagDto>> TagStatsAsync(Viewer v, List<string> keys, CancellationToken ct)
        {
            if (keys.Count == 0) return new();
            var visible = Visible(v);
            var since = DateTime.UtcNow.AddDays(-7);
            var totals = await (
                from tag in context.FeedPostTags.AsNoTracking()
                join post in visible on tag.FeedPostId equals post.FeedPostId
                where keys.Contains(tag.Tag)
                group tag by tag.Tag into g
                select new { Tag = g.Key, N = g.Count(), Display = g.Max(x => x.Display) }).ToListAsync(ct);
            var week = await (
                from tag in context.FeedPostTags.AsNoTracking()
                join post in visible on tag.FeedPostId equals post.FeedPostId
                where keys.Contains(tag.Tag) && post.CreatedAt >= since
                group tag by tag.Tag into g
                select new { Tag = g.Key, N = g.Count() }).ToListAsync(ct);
            var result = new List<FeedTagDto>();
            foreach (var key in keys)
            {
                var total = totals.FirstOrDefault(x => string.Equals(x.Tag, key, StringComparison.OrdinalIgnoreCase));
                if (total == null) continue;
                result.Add(new FeedTagDto
                {
                    Key = key,
                    Tag = string.IsNullOrEmpty(total.Display) ? key : total.Display,
                    Posts = total.N,
                    Week = week.FirstOrDefault(x => string.Equals(x.Tag, key, StringComparison.OrdinalIgnoreCase))?.N ?? 0,
                });
            }
            return result;
        }

        /// <summary>
        /// ES: Sin texto: las etiquetas más usadas en los últimos 7 días. Con texto: las que empiezan así
        /// (o solo esa, con exact). Siempre contando únicamente lo que el lector puede ver.
        /// </summary>
        public async Task<ResponseContract<List<FeedTagDto>>> TagsAsync(Guid me, string? q, bool exact, CancellationToken ct = default)
        {
            var v = await ViewerAsync(me, ct);
            var key = FeedText.Key(q);
            var visible = Visible(v);
            List<string> keys;
            if (key.Length == 0)
            {
                var since = DateTime.UtcNow.AddDays(-7);
                var top = await (
                    from tag in context.FeedPostTags.AsNoTracking()
                    join post in visible on tag.FeedPostId equals post.FeedPostId
                    where post.CreatedAt >= since
                    group tag by tag.Tag into g
                    select new { Tag = g.Key, N = g.Count() })
                    .OrderByDescending(x => x.N).ThenBy(x => x.Tag).Take(8).ToListAsync(ct);
                keys = top.Select(x => x.Tag).ToList();
            }
            else if (exact)
            {
                keys = new() { key };
            }
            else
            {
                var found = await (
                    from tag in context.FeedPostTags.AsNoTracking()
                    join post in visible on tag.FeedPostId equals post.FeedPostId
                    where tag.Tag.StartsWith(key)
                    group tag by tag.Tag into g
                    select new { Tag = g.Key, N = g.Count() })
                    .OrderByDescending(x => x.N).ThenBy(x => x.Tag).Take(8).ToListAsync(ct);
                keys = found.Select(x => x.Tag).ToList();
            }
            return ResponseContract<List<FeedTagDto>>.Ok(await TagStatsAsync(v, keys, ct));
        }

        // ── Menciones ──

        /// <summary>
        /// ES: Personas para mencionar. Sin texto: a quienes sigues y tu equipo. Con texto: por nombre,
        /// primero a quienes sigues.
        /// </summary>
        public async Task<ResponseContract<List<FeedPersonDto>>> MentionSuggestionsAsync(Guid me, string? q, CancellationToken ct = default)
        {
            var v = await ViewerAsync(me, ct);
            var text = (q ?? "").Trim().TrimStart('@').Trim();
            if (text.Length > 60) text = text[..60];
            var hidden = v.Hidden;
            var following = v.Following;
            List<Guid> ids;
            if (text.Length == 0)
            {
                var teams = v.Teams;
                var mates = teams.Count == 0 ? new List<Guid>() : await context.TeamsUsers.AsNoTracking()
                    .Where(tu => teams.Contains(tu.TeamId) && tu.Status && tu.UserId != me)
                    .Select(tu => tu.UserId).Distinct().Take(20).ToListAsync(ct);
                var coaches = teams.Count == 0 ? new List<Guid>() : await context.Teams.AsNoTracking()
                    .Where(team => teams.Contains(team.TeamId) && team.CoachId != me)
                    .Select(team => team.CoachId).Distinct().ToListAsync(ct);
                ids = following.Take(20).Concat(coaches).Concat(mates)
                    .Where(id => !hidden.Contains(id)).Distinct().Take(8).ToList();
            }
            else
            {
                var found = await SearchPeopleAsync(me, text, hidden, 30, ct);
                ids = found.OrderByDescending(id => following.Contains(id)).Take(8).ToList();
            }
            return ResponseContract<List<FeedPersonDto>>.Ok(await PeopleOfAsync(me, ids, ct));
        }

        // ── Búsqueda ──

        /// <summary>
        /// ES: Busca etiquetas, personas y publicaciones. "#texto" busca solo etiquetas y sus publicaciones;
        /// "@texto", solo personas. Las publicaciones respetan el alcance: nunca aparece lo que el lector no puede ver.
        /// </summary>
        public async Task<ResponseContract<FeedSearchDto>> SearchAsync(
            Guid me, string? q, DateTime? before, int limit, CancellationToken ct = default, bool includePosts = true)
        {
            var text = (q ?? "").Trim();
            var result = new FeedSearchDto { Query = text };
            var onlyTags = text.StartsWith('#');
            var onlyPeople = text.StartsWith('@');
            var bare = text.TrimStart('#', '@').Trim();
            if (bare.Length > 80) bare = bare[..80];
            if (bare.Length < 2) return ResponseContract<FeedSearchDto>.Ok(result);

            var v = await ViewerAsync(me, ct);
            var firstPage = before == null;
            var key = FeedText.Key(bare);

            if (firstPage && !onlyPeople && key.Length >= 2)
            {
                var visible = Visible(v);
                var found = await (
                    from tag in context.FeedPostTags.AsNoTracking()
                    join post in visible on tag.FeedPostId equals post.FeedPostId
                    where tag.Tag.StartsWith(key)
                    group tag by tag.Tag into g
                    select new { Tag = g.Key, N = g.Count() })
                    .OrderByDescending(x => x.N).ThenBy(x => x.Tag).Take(6).ToListAsync(ct);
                // La coincidencia exacta va primero.
                var keys = found.Select(x => x.Tag)
                    .OrderByDescending(x => string.Equals(x, key, StringComparison.OrdinalIgnoreCase)).ToList();
                result.Tags = await TagStatsAsync(v, keys, ct);
            }

            if (firstPage && !onlyTags)
                result.People = await PeopleOfAsync(me, await SearchPeopleAsync(me, bare, v.Hidden, 12, ct), ct);

            if (!onlyPeople && includePosts)
            {
                var posts = Visible(v);
                if (onlyTags)
                {
                    if (key.Length < 2) return ResponseContract<FeedSearchDto>.Ok(result);
                    // Si la etiqueta existe tal cual, solo esa; si no, las que empiezan así.
                    var exists = await context.FeedPostTags.AsNoTracking().AnyAsync(tag => tag.Tag == key, ct);
                    posts = exists
                        ? posts.Where(p => context.FeedPostTags.Any(tag => tag.FeedPostId == p.FeedPostId && tag.Tag == key))
                        : posts.Where(p => context.FeedPostTags.Any(tag => tag.FeedPostId == p.FeedPostId && tag.Tag.StartsWith(key)));
                }
                else
                {
                    posts = posts.Where(p => p.Text.Contains(bare));
                }
                if (before is { } limitDate)
                {
                    var utc = limitDate.ToUniversalTime();
                    posts = posts.Where(p => p.CreatedAt < utc);
                }
                var take = Math.Clamp(limit <= 0 ? 15 : limit, 1, 50);
                var rows = await posts.OrderByDescending(p => p.CreatedAt).Take(take + 1).ToListAsync(ct);
                var more = rows.Count > take;
                if (more) rows = rows.Take(take).ToList();
                result.Posts = await MapAsync(v, rows, ct);
                result.NextBefore = more ? Utc(rows[^1].CreatedAt) : null;
            }
            return ResponseContract<FeedSearchDto>.Ok(result);
        }

        // ── Reportes de comentarios ──

        public async Task<ResponseContract<bool>> ReportCommentAsync(Guid me, Guid commentId, ReportFeedPostDto dto, CancellationToken ct = default)
        {
            var comment = await context.FeedComments.AsNoTracking()
                .FirstOrDefaultAsync(c => c.FeedCommentId == commentId && c.DeletedAt == null && c.HiddenAt == null, ct);
            if (comment == null) return ResponseContract<bool>.NotFound("El comentario no existe.");
            if (comment.AuthorId == me) return ResponseContract<bool>.Invalid("No puedes reportar tu propio comentario.");
            var v = await ViewerAsync(me, ct);
            if (await VisiblePostAsync(v, comment.FeedPostId, ct) == null)
                return ResponseContract<bool>.NotFound("La publicación no existe o no puedes verla.");
            var reason = FeedReportReasons.Normalize(dto.Reason);
            var details = string.IsNullOrWhiteSpace(dto.Details) ? null : dto.Details.Trim();
            if (details?.Length > 500) details = details[..500];

            var open = await context.FeedCommentReports
                .FirstOrDefaultAsync(r => r.FeedCommentId == commentId && r.ReporterId == me && r.Status == "open", ct);
            if (open != null)
            {
                open.Reason = reason;
                open.Details = details;
            }
            else
            {
                context.FeedCommentReports.Add(new FeedCommentReport
                {
                    FeedCommentReportId = Guid.NewGuid(), FeedCommentId = commentId, FeedPostId = comment.FeedPostId,
                    ReporterId = me, Reason = reason, Details = details, Status = "open", CreatedAt = DateTime.UtcNow,
                });
            }
            await context.SaveChangesAsync(ct);
            var n = await context.FeedCommentReports.CountAsync(r => r.FeedCommentId == commentId && r.Status == "open", ct);
            await context.FeedComments.Where(c => c.FeedCommentId == commentId)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.ReportCount, n), ct);
            return ResponseContract<bool>.Ok(true, "Gracias. Un moderador revisará el comentario.");
        }

        // ── Back office: comentarios ──

        private async Task<List<AdminFeedCommentDto>> MapAdminCommentsAsync(List<FeedComment> rows, bool onlyOpenReports, CancellationToken ct)
        {
            if (rows.Count == 0) return new();
            var ids = rows.Select(c => c.FeedCommentId).ToList();
            var postIds = rows.Select(c => c.FeedPostId).Distinct().ToList();
            var posts = await context.FeedPosts.AsNoTracking().Where(p => postIds.Contains(p.FeedPostId))
                .Select(p => new { p.FeedPostId, p.AuthorId, p.Text }).ToDictionaryAsync(p => p.FeedPostId, ct);
            var reports = await context.FeedCommentReports.AsNoTracking()
                .Where(r => ids.Contains(r.FeedCommentId) && (!onlyOpenReports || r.Status == "open"))
                .OrderByDescending(r => r.CreatedAt).Take(500).ToListAsync(ct);
            var people = await AuthorsAsync(rows.Select(c => c.AuthorId)
                .Concat(posts.Values.Select(p => p.AuthorId))
                .Concat(reports.Select(r => r.ReporterId)), ct);
            return rows.Select(c =>
            {
                posts.TryGetValue(c.FeedPostId, out var post);
                return new AdminFeedCommentDto
                {
                    CommentId = c.FeedCommentId,
                    PostId = c.FeedPostId,
                    Author = people[c.AuthorId],
                    Text = c.Text,
                    IsReply = c.ParentCommentId != null,
                    CreatedAt = Utc(c.CreatedAt),
                    PostAuthorName = post == null ? "Publicación eliminada" : people[post.AuthorId].Name,
                    PostExcerpt = FeedText.Excerpt(post?.Text, 160),
                    OpenReports = c.ReportCount,
                    Reports = reports.Where(r => r.FeedCommentId == c.FeedCommentId).Select(r => new AdminFeedReportItemDto
                    {
                        ReporterName = people[r.ReporterId].Name,
                        Reason = r.Reason,
                        ReasonLabel = FeedReportReasons.Label(r.Reason),
                        Details = r.Details,
                        CreatedAt = Utc(r.CreatedAt),
                    }).ToList(),
                    Hidden = c.HiddenAt != null,
                    HiddenReason = c.HiddenAt != null ? c.HiddenReason : null,
                    HiddenAt = c.HiddenAt is { } hiddenAt ? Utc(hiddenAt) : null,
                };
            }).ToList();
        }

        /// <summary>ES: Comentarios por moderar. status: reported (con reportes abiertos, por defecto) | hidden.</summary>
        public async Task<ResponseContract<PagedResult<AdminFeedCommentDto>>> CommentQueueAsync(
            string? status, string? q, PageQuery page, CancellationToken ct = default)
        {
            var st = (status ?? "reported").Trim().ToLowerInvariant();
            var comments = context.FeedComments.AsNoTracking().Where(c => c.DeletedAt == null);
            comments = st == "hidden"
                ? comments.Where(c => c.HiddenAt != null)
                : comments.Where(c => c.HiddenAt == null && c.ReportCount > 0);
            var text = (q ?? "").Trim();
            if (text.Length >= 2) comments = comments.Where(c => c.Text.Contains(text));

            var total = await comments.CountAsync(ct);
            var ordered = st == "hidden"
                ? comments.OrderByDescending(c => c.HiddenAt)
                : comments.OrderByDescending(c => c.ReportCount).ThenByDescending(c => c.CreatedAt);
            var rows = await ordered.Skip(page.Skip).Take(page.PageSize).ToListAsync(ct);
            return ResponseContract<PagedResult<AdminFeedCommentDto>>.Ok(new PagedResult<AdminFeedCommentDto>
            {
                Page = page.Page,
                PageSize = page.PageSize,
                TotalItems = total,
                Items = await MapAdminCommentsAsync(rows, st != "hidden", ct),
            });
        }

        /// <summary>ES: Oculta (con motivo), restaura o descarta los reportes de un comentario.</summary>
        public async Task<ResponseContract<AdminFeedCommentDto>> AdminModerateCommentAsync(
            Guid adminId, Guid commentId, AdminFeedModerateDto dto, CancellationToken ct = default)
        {
            var comment = await context.FeedComments.FirstOrDefaultAsync(c => c.FeedCommentId == commentId && c.DeletedAt == null, ct);
            if (comment == null) return ResponseContract<AdminFeedCommentDto>.NotFound("El comentario no existe.");
            var now = DateTime.UtcNow;
            var action = (dto.Action ?? "").Trim().ToLowerInvariant();
            var note = string.IsNullOrWhiteSpace(dto.Reason) ? null : dto.Reason.Trim();
            if (note?.Length > 300) note = note[..300];
            string? category = null;
            string reportStatus;
            switch (action)
            {
                case "hide":
                    category = FeedModerationReasons.Normalize(dto.Category) ?? FeedModerationReasons.Other;
                    if (category == FeedModerationReasons.Other && note == null)
                        return ResponseContract<AdminFeedCommentDto>.Invalid("Escribe el motivo para el autor.");
                    comment.HiddenAt = now;
                    var label = FeedModerationReasons.Label(category);
                    comment.HiddenReason = note == null ? label + "." : $"{label}. {note}";
                    if (comment.HiddenReason.Length > 300) comment.HiddenReason = comment.HiddenReason[..300];
                    reportStatus = "actioned";
                    break;
                case "restore":
                    comment.HiddenAt = null;
                    comment.HiddenReason = null;
                    reportStatus = "dismissed";
                    break;
                case "dismiss":
                    reportStatus = "dismissed";
                    break;
                default:
                    return ResponseContract<AdminFeedCommentDto>.Invalid("Acción no válida (hide, restore o dismiss).");
            }
            comment.ReportCount = 0;
            context.FeedModerationLogs.Add(new FeedModerationLog
            {
                FeedModerationLogId = Guid.NewGuid(),
                FeedPostId = comment.FeedPostId,
                FeedCommentId = commentId,
                ModeratorId = adminId,
                Action = action,
                Reason = category,
                Note = note,
                CreatedAt = now,
            });
            await context.SaveChangesAsync(ct);
            await context.FeedCommentReports.Where(r => r.FeedCommentId == commentId && r.Status == "open")
                .ExecuteUpdateAsync(s => s
                    .SetProperty(r => r.Status, reportStatus)
                    .SetProperty(r => r.ResolvedById, (Guid?)adminId)
                    .SetProperty(r => r.ResolvedAt, (DateTime?)now), ct);
            if (action != "dismiss") await RecountCommentsAsync(comment.FeedPostId, ct);

            try
            {
                if (action == "hide")
                {
                    await notifier.NotifyAsync(comment.AuthorId, adminId, NotificationKinds.General,
                        "Ocultamos uno de tus comentarios",
                        $"Motivo: {comment.HiddenReason} Recuerda que la comunidad es para compartir sobre la boccia y el deporte con respeto.",
                        comment.FeedPostId, ct, $"{TargetPost}:{comment.FeedPostId}");
                }
                else if (action == "restore")
                {
                    await notifier.NotifyAsync(comment.AuthorId, adminId, NotificationKinds.General,
                        "Tu comentario volvió a la comunidad",
                        "Lo revisamos de nuevo y ya lo pueden ver las demás personas.",
                        comment.FeedPostId, ct, $"{TargetPost}:{comment.FeedPostId}");
                }
            }
            catch { }
            var mapped = await MapAdminCommentsAsync(new() { comment }, action != "hide", ct);
            return ResponseContract<AdminFeedCommentDto>.Ok(mapped[0], action switch
            {
                "hide" => "Comentario oculto. Le avisamos al autor.",
                "restore" => "Comentario restaurado",
                _ => "Reportes descartados",
            });
        }
    }
}
