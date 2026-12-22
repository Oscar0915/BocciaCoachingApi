using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.Email;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Interfaces;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.BackOffice
{
    /// <summary>
    /// ES: Back office — anuncios para los usuarios de la app: mantenimientos, novedades, eventos.
    /// Cada anuncio crea una notificación en la bandeja (y su push automático) y, si se pide, un correo.
    /// </summary>
    public sealed class SendAnnouncementDto
    {
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;

        /// <summary>ES: all | coaches | athletes | entity-admins | org.</summary>
        public string Audience { get; set; } = "all";

        /// <summary>ES: Solo cuando Audience = org.</summary>
        public Guid? OrganizationId { get; set; }

        public bool SendEmail { get; set; }
    }

    public sealed class AnnouncementDto
    {
        public Guid AnnouncementId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string Audience { get; set; } = "all";
        public Guid? OrganizationId { get; set; }
        public string? OrganizationName { get; set; }
        public bool SendEmail { get; set; }
        public string SentByName { get; set; } = string.Empty;
        public int Recipients { get; set; }
        public int EmailsSent { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public interface IAnnouncementService
    {
        Task<ResponseContract<int>> CountRecipientsAsync(string audience, Guid? organizationId, CancellationToken ct = default);
        Task<ResponseContract<AnnouncementDto>> SendAsync(Guid actorId, SendAnnouncementDto dto, CancellationToken ct = default);
        Task<ResponseContract<PagedResult<AnnouncementDto>>> ListAsync(PageQuery query, CancellationToken ct = default);
    }

    public sealed class AnnouncementService(ApplicationDbContext context, IEmailService email) : IAnnouncementService
    {
        /// <summary>ES: Tope de correos por anuncio, para no tumbar el servicio de correo.</summary>
        public const int MaxEmails = 500;

        public static readonly string[] Audiences = { "all", "coaches", "athletes", "entity-admins", "org" };

        public async Task<ResponseContract<int>> CountRecipientsAsync(string audience, Guid? organizationId, CancellationToken ct = default)
        {
            var (query, error) = Recipients(audience, organizationId);
            if (error != null) return ResponseContract<int>.Invalid(error);
            return ResponseContract<int>.Ok(await query!.CountAsync(ct));
        }

        public async Task<ResponseContract<AnnouncementDto>> SendAsync(Guid actorId, SendAnnouncementDto dto, CancellationToken ct = default)
        {
            var title = (dto.Title ?? string.Empty).Trim();
            var message = (dto.Message ?? string.Empty).Trim();
            if (title.Length is < 5 or > 150) return ResponseContract<AnnouncementDto>.Invalid("El título debe tener entre 5 y 150 caracteres.");
            if (message.Length is < 10 or > 2000) return ResponseContract<AnnouncementDto>.Invalid("El mensaje debe tener entre 10 y 2000 caracteres.");

            var (query, error) = Recipients(dto.Audience, dto.OrganizationId);
            if (error != null) return ResponseContract<AnnouncementDto>.Invalid(error);
            var recipients = await query!.ToListAsync(ct);
            if (recipients.Count == 0) return ResponseContract<AnnouncementDto>.Invalid("No hay nadie en esa audiencia.");
            if (dto.SendEmail && recipients.Count > MaxEmails)
                return ResponseContract<AnnouncementDto>.Invalid(
                    $"Son {recipients.Count} personas y el correo tiene un tope de {MaxEmails} por anuncio. Envíalo sin correo o a una audiencia más pequeña.");

            var announcement = new Announcement
            {
                Title = title,
                Message = message,
                Audience = dto.Audience,
                OrganizationId = dto.Audience == "org" ? dto.OrganizationId : null,
                SendEmail = dto.SendEmail,
                SentById = actorId,
                Recipients = recipients.Count,
                CreatedAt = DateTime.UtcNow,
            };
            context.Announcements.Add(announcement);

            // La bandeja de cada uno; el push sale solo al guardar (interceptor de NotificationMessage).
            var now = DateTime.UtcNow;
            foreach (var r in recipients)
                context.NotificationMessage.Add(new NotificationMessage
                {
                    NotificationMessageId = Guid.NewGuid(),
                    ReceiverId = r.UserId,
                    SenderId = actorId,
                    NotificationTypeId = NotificationKinds.TypeId(NotificationKinds.General),
                    Kind = NotificationKinds.General,
                    Title = title,
                    Message = message,
                    ReferenceId = announcement.AnnouncementId,
                    Status = true,
                    CreatedAt = now,
                });
            await context.SaveChangesAsync(ct);

            if (dto.SendEmail)
            {
                var sent = 0;
                foreach (var r in recipients.Where(r => !string.IsNullOrWhiteSpace(r.Email)))
                {
                    var ok = await email.SendEmailNotificationAsync(new EmailNotificationDto
                    {
                        ToEmail = r.Email!,
                        ToName = r.Name,
                        Subject = title,
                        HtmlBody = EmailBody(title, message),
                    });
                    if (ok) sent++;
                }
                announcement.EmailsSent = sent;
                await context.SaveChangesAsync(ct);
            }

            return ResponseContract<AnnouncementDto>.Ok(await ToDtoAsync(announcement, ct),
                $"Anuncio enviado a {recipients.Count} {(recipients.Count == 1 ? "persona" : "personas")}");
        }

        public async Task<ResponseContract<PagedResult<AnnouncementDto>>> ListAsync(PageQuery query, CancellationToken ct = default)
        {
            var page = Math.Max(1, query.Page);
            var size = Math.Clamp(query.PageSize, 1, 100);
            var total = await context.Announcements.CountAsync(ct);
            var rows = await context.Announcements.AsNoTracking()
                .OrderByDescending(a => a.CreatedAt)
                .Skip((page - 1) * size).Take(size)
                .ToListAsync(ct);
            var items = new List<AnnouncementDto>();
            foreach (var a in rows) items.Add(await ToDtoAsync(a, ct));
            return ResponseContract<PagedResult<AnnouncementDto>>.Ok(new PagedResult<AnnouncementDto>
            {
                Page = page, PageSize = size, TotalItems = total, Items = items,
            });
        }

        private sealed record Recipient(Guid UserId, string? Email, string Name);

        private (IQueryable<Recipient>? Query, string? Error) Recipients(string audience, Guid? organizationId)
        {
            var users = context.Users.AsNoTracking().Where(u => u.Status != false);
            switch ((audience ?? "").Trim().ToLowerInvariant())
            {
                case "all":
                    break;
                case "coaches":
                    users = users.Where(u => u.UserRoles!.Any(r => r.RolId == RoleIds.Coach));
                    break;
                case "athletes":
                    users = users.Where(u => u.UserRoles!.Any(r => r.RolId == RoleIds.Athlete));
                    break;
                case "entity-admins":
                    users = users.Where(u => context.OrganizationMembers.Any(m =>
                        m.UserId == u.UserId && m.Role == "admin" && m.Status == "active"));
                    break;
                case "org":
                    if (organizationId is not { } orgId) return (null, "Elige la entidad destinataria.");
                    users = users.Where(u => context.OrganizationMembers.Any(m =>
                        m.UserId == u.UserId && m.OrganizationId == orgId && m.Status == "active"));
                    break;
                default:
                    return (null, "Audiencia no válida.");
            }
            return (users.Select(u => new Recipient(u.UserId, u.Email, (u.FirstName + " " + u.LastName).Trim())), null);
        }

        private async Task<AnnouncementDto> ToDtoAsync(Announcement a, CancellationToken ct) => new()
        {
            AnnouncementId = a.AnnouncementId,
            Title = a.Title,
            Message = a.Message,
            Audience = a.Audience,
            OrganizationId = a.OrganizationId,
            OrganizationName = a.OrganizationId == null
                ? null
                : await context.Organizations.AsNoTracking().Where(o => o.OrganizationId == a.OrganizationId)
                    .Select(o => o.Name).FirstOrDefaultAsync(ct),
            SendEmail = a.SendEmail,
            SentByName = await context.Users.AsNoTracking().Where(u => u.UserId == a.SentById)
                .Select(u => (u.FirstName + " " + u.LastName).Trim()).FirstOrDefaultAsync(ct) ?? "—",
            Recipients = a.Recipients,
            EmailsSent = a.EmailsSent,
            CreatedAt = DateTime.SpecifyKind(a.CreatedAt, DateTimeKind.Utc),
        };

        private static string EmailBody(string title, string message) => $"""
            <div style="font-family:Arial,sans-serif;max-width:560px;margin:0 auto;padding:24px;">
              <h2 style="color:#2f5d78;margin:0 0 12px;">{System.Net.WebUtility.HtmlEncode(title)}</h2>
              <p style="color:#333;line-height:1.5;white-space:pre-line;">{System.Net.WebUtility.HtmlEncode(message)}</p>
              <p style="color:#888;font-size:12px;margin-top:24px;">Boccia Coaching · Este anuncio también está en las notificaciones de tu app.</p>
            </div>
            """;
    }
}
