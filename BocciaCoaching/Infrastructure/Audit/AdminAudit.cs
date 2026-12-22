using BocciaCoaching.Data;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Infrastructure.Audit
{
    /// <summary>
    /// ES: Auditoría del back office: registra cada acción que cambia algo (POST, PUT, DELETE)
    /// en las rutas <c>api/v1/admin/…</c>, con quién la hizo, cuándo y el resultado. Guarda
    /// método y ruta, nunca el cuerpo, para no copiar contraseñas ni datos personales.
    /// </summary>
    public sealed class AdminAuditMiddleware(RequestDelegate next, ILogger<AdminAuditMiddleware> logger)
    {
        private static readonly string[] Methods = { "POST", "PUT", "DELETE", "PATCH" };

        public async Task InvokeAsync(HttpContext context, IServiceScopeFactory scopes)
        {
            await next(context);

            try
            {
                if (!Methods.Contains(context.Request.Method)) return;
                var path = context.Request.Path.Value ?? string.Empty;
                if (!path.StartsWith("/api/v1/admin", StringComparison.OrdinalIgnoreCase)) return;
                var user = context.User;
                if (user?.Identity?.IsAuthenticated != true) return;
                var actor = user.GetUserId();
                if (actor == Guid.Empty) return;

                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var query = context.Request.QueryString.HasValue ? context.Request.QueryString.Value : null;
                db.AdminAuditLogs.Add(new AdminAuditLog
                {
                    ActorId = actor,
                    Method = context.Request.Method,
                    Path = path.Length > 300 ? path[..300] : path,
                    Query = query is { Length: > 300 } ? query[..300] : query,
                    StatusCode = context.Response.StatusCode,
                    CreatedAt = DateTime.UtcNow,
                });
                await db.SaveChangesAsync();
            }
            catch (Exception e)
            {
                // La auditoría nunca debe tumbar la petición.
                logger.LogWarning(e, "No se pudo registrar la auditoría de {Path}", context.Request.Path);
            }
        }
    }

    public sealed class AuditEntryDto
    {
        public Guid AdminAuditLogId { get; set; }
        public Guid ActorId { get; set; }
        public string ActorName { get; set; } = string.Empty;
        public string Method { get; set; } = string.Empty;
        public string Path { get; set; } = string.Empty;
        public string? Query { get; set; }
        public int StatusCode { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public sealed class AuditQuery : PageQuery
    {
        /// <summary>Busca en la ruta.</summary>
        public string? Search { get; set; }
        public Guid? ActorId { get; set; }
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
    }

    public interface IAdminAuditService
    {
        Task<ResponseContract<PagedResult<AuditEntryDto>>> SearchAsync(AuditQuery query, CancellationToken ct = default);
    }

    public sealed class AdminAuditService(ApplicationDbContext context) : IAdminAuditService
    {
        public async Task<ResponseContract<PagedResult<AuditEntryDto>>> SearchAsync(AuditQuery query, CancellationToken ct = default)
        {
            var rows = context.AdminAuditLogs.AsNoTracking();
            if (query.ActorId is { } actor) rows = rows.Where(r => r.ActorId == actor);
            if (query.From is { } from) rows = rows.Where(r => r.CreatedAt >= from.ToUniversalTime());
            if (query.To is { } to) rows = rows.Where(r => r.CreatedAt <= to.ToUniversalTime());
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var s = query.Search.Trim();
                rows = rows.Where(r => r.Path.Contains(s));
            }

            var page = Math.Max(1, query.Page);
            var size = Math.Clamp(query.PageSize, 1, 100);
            var total = await rows.CountAsync(ct);
            var items = await rows.OrderByDescending(r => r.CreatedAt)
                .Skip((page - 1) * size).Take(size).ToListAsync(ct);
            var actorIds = items.Select(i => i.ActorId).Distinct().ToList();
            var names = await context.Users.AsNoTracking().Where(u => actorIds.Contains(u.UserId))
                .Select(u => new { u.UserId, Name = (u.FirstName + " " + u.LastName).Trim(), u.Email })
                .ToDictionaryAsync(u => u.UserId, ct);
            return ResponseContract<PagedResult<AuditEntryDto>>.Ok(new PagedResult<AuditEntryDto>
            {
                Page = page,
                PageSize = size,
                TotalItems = total,
                Items = items.Select(r => new AuditEntryDto
                {
                    AdminAuditLogId = r.AdminAuditLogId,
                    ActorId = r.ActorId,
                    ActorName = names.TryGetValue(r.ActorId, out var u)
                        ? (u.Name.Length > 0 ? u.Name : u.Email ?? "—")
                        : "—",
                    Method = r.Method,
                    Path = r.Path,
                    Query = r.Query,
                    StatusCode = r.StatusCode,
                    CreatedAt = DateTime.SpecifyKind(r.CreatedAt, DateTimeKind.Utc),
                }).ToList(),
            });
        }
    }
}
