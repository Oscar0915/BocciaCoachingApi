using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Organizations
{
    /// <summary>
    /// ES: Avisos de la entidad a su gente ("entrenamiento cancelado", "concentración el sábado").
    /// Reutiliza la tabla Announcement del back office y la bandeja de notificaciones: cada aviso
    /// crea una notificación por miembro y el push sale solo (interceptor de NotificationMessage).
    /// Sin correo: es un canal rápido de la entidad, no un boletín.
    /// </summary>
    public sealed class SendOrgAnnouncementDto
    {
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;

        /// <summary>ES: all | coaches | athletes.</summary>
        public string Audience { get; set; } = "all";
    }

    public sealed class OrgAnnouncementDto
    {
        public Guid AnnouncementId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;

        /// <summary>ES: all | coaches | athletes.</summary>
        public string Audience { get; set; } = "all";

        public string SentByName { get; set; } = string.Empty;
        public int Recipients { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public interface IOrgAnnouncementService
    {
        Task<ResponseContract<int>> CountRecipientsAsync(Guid userId, Guid orgId, string audience, CancellationToken ct = default);
        Task<ResponseContract<OrgAnnouncementDto>> SendAsync(Guid userId, Guid orgId, SendOrgAnnouncementDto dto, CancellationToken ct = default);
        Task<ResponseContract<List<OrgAnnouncementDto>>> ListAsync(Guid userId, Guid orgId, CancellationToken ct = default);
    }

    public sealed class OrgAnnouncementService(ApplicationDbContext context) : IOrgAnnouncementService
    {
        /// <summary>ES: Cuántos avisos recientes devuelve la lista de la entidad.</summary>
        public const int ListSize = 30;

        /// <summary>ES: En la tabla Announcement los de entidad se guardan como org | org-coaches | org-athletes.</summary>
        private static string? StoredAudience(string audience) => (audience ?? "").Trim().ToLowerInvariant() switch
        {
            "all" => "org",
            "coaches" => "org-coaches",
            "athletes" => "org-athletes",
            _ => null,
        };

        private static string AppAudience(string stored) => stored switch
        {
            "org-coaches" => "coaches",
            "org-athletes" => "athletes",
            _ => "all",
        };

        public async Task<ResponseContract<int>> CountRecipientsAsync(Guid userId, Guid orgId, string audience, CancellationToken ct = default)
        {
            if (!await AdministersAsync(userId, orgId, ct)) return ResponseContract<int>.Forbidden("Solo el administrador de la entidad envía avisos.");
            var stored = StoredAudience(audience);
            if (stored == null) return ResponseContract<int>.Invalid("Audiencia no válida.");
            return ResponseContract<int>.Ok(await Recipients(orgId, stored, userId).CountAsync(ct));
        }

        public async Task<ResponseContract<OrgAnnouncementDto>> SendAsync(Guid userId, Guid orgId, SendOrgAnnouncementDto dto, CancellationToken ct = default)
        {
            if (!await AdministersAsync(userId, orgId, ct)) return ResponseContract<OrgAnnouncementDto>.Forbidden("Solo el administrador de la entidad envía avisos.");
            var stored = StoredAudience(dto.Audience);
            if (stored == null) return ResponseContract<OrgAnnouncementDto>.Invalid("Audiencia no válida.");

            var title = (dto.Title ?? string.Empty).Trim();
            var message = (dto.Message ?? string.Empty).Trim();
            if (title.Length is < 5 or > 150) return ResponseContract<OrgAnnouncementDto>.Invalid("El título debe tener entre 5 y 150 caracteres.");
            if (message.Length is < 10 or > 2000) return ResponseContract<OrgAnnouncementDto>.Invalid("El mensaje debe tener entre 10 y 2000 caracteres.");

            var recipients = await Recipients(orgId, stored, userId).ToListAsync(ct);
            if (recipients.Count == 0) return ResponseContract<OrgAnnouncementDto>.Invalid("No hay nadie en esa audiencia todavía.");

            var announcement = new Announcement
            {
                Title = title,
                Message = message,
                Audience = stored,
                OrganizationId = orgId,
                SendEmail = false,
                SentById = userId,
                Recipients = recipients.Count,
                CreatedAt = DateTime.UtcNow,
            };
            context.Announcements.Add(announcement);

            // La bandeja de cada miembro; el push sale solo al guardar (interceptor de NotificationMessage).
            var orgName = await context.Organizations.AsNoTracking()
                .Where(o => o.OrganizationId == orgId).Select(o => o.Name).FirstOrDefaultAsync(ct) ?? "Tu entidad";
            var now = DateTime.UtcNow;
            foreach (var receiverId in recipients)
                context.NotificationMessage.Add(new NotificationMessage
                {
                    NotificationMessageId = Guid.NewGuid(),
                    ReceiverId = receiverId,
                    SenderId = userId,
                    NotificationTypeId = NotificationKinds.TypeId(NotificationKinds.General),
                    Kind = NotificationKinds.General,
                    Title = $"{orgName}: {title}",
                    Message = message,
                    ReferenceId = announcement.AnnouncementId,
                    Status = true,
                    CreatedAt = now,
                });
            await context.SaveChangesAsync(ct);

            return ResponseContract<OrgAnnouncementDto>.Ok(await ToDtoAsync(announcement, ct),
                $"Aviso enviado a {recipients.Count} {(recipients.Count == 1 ? "persona" : "personas")}");
        }

        public async Task<ResponseContract<List<OrgAnnouncementDto>>> ListAsync(Guid userId, Guid orgId, CancellationToken ct = default)
        {
            if (!await AdministersAsync(userId, orgId, ct)) return ResponseContract<List<OrgAnnouncementDto>>.Forbidden("Solo el administrador de la entidad ve sus avisos.");
            var rows = await context.Announcements.AsNoTracking()
                .Where(a => a.OrganizationId == orgId && a.Audience.StartsWith("org"))
                .OrderByDescending(a => a.CreatedAt)
                .Take(ListSize)
                .ToListAsync(ct);
            var items = new List<OrgAnnouncementDto>();
            foreach (var a in rows) items.Add(await ToDtoAsync(a, ct));
            return ResponseContract<List<OrgAnnouncementDto>>.Ok(items);
        }

        /// <summary>ES: Administrador activo de la entidad, o Admin de la plataforma.</summary>
        private async Task<bool> AdministersAsync(Guid userId, Guid orgId, CancellationToken ct)
        {
            if (await context.OrganizationMembers.AsNoTracking().AnyAsync(m =>
                    m.OrganizationId == orgId && m.UserId == userId && m.Role == "admin" && m.Status == "active", ct))
                return true;
            return await context.UserRoles.AsNoTracking().AnyAsync(r => r.UserId == userId && r.RolId == RoleIds.Admin, ct);
        }

        /// <summary>ES: Miembros activos de la entidad con cuenta, menos quien envía. "all" incluye también a los otros administradores.</summary>
        private IQueryable<Guid> Recipients(Guid orgId, string stored, Guid senderId)
        {
            var members = context.OrganizationMembers.AsNoTracking()
                .Where(m => m.OrganizationId == orgId && m.Status == "active" && m.UserId != null && m.UserId != senderId);
            members = stored switch
            {
                "org-coaches" => members.Where(m => m.Role == "coach"),
                "org-athletes" => members.Where(m => m.Role == "athlete"),
                _ => members,
            };
            return members
                .Where(m => context.Users.Any(u => u.UserId == m.UserId && u.Status != false))
                .Select(m => m.UserId!.Value)
                .Distinct();
        }

        private async Task<OrgAnnouncementDto> ToDtoAsync(Announcement a, CancellationToken ct) => new()
        {
            AnnouncementId = a.AnnouncementId,
            Title = a.Title,
            Message = a.Message,
            Audience = AppAudience(a.Audience),
            SentByName = await context.Users.AsNoTracking().Where(u => u.UserId == a.SentById)
                .Select(u => (u.FirstName + " " + u.LastName).Trim()).FirstOrDefaultAsync(ct) ?? "—",
            Recipients = a.Recipients,
            CreatedAt = DateTime.SpecifyKind(a.CreatedAt, DateTimeKind.Utc),
        };
    }
}
