using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using BocciaCoaching.Data;
using BocciaCoaching.Models.Entities;
using FirebaseAdmin.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>ES: Token de Firebase Cloud Messaging de un dispositivo o navegador del usuario.</summary>
    [Table("UserPushToken")]
    public class UserPushToken
    {
        [Key]
        public Guid UserPushTokenId { get; set; } = Guid.NewGuid();

        public Guid UserId { get; set; }

        /// <summary>ES: Token FCM (único).</summary>
        [MaxLength(512)]
        public string Token { get; set; } = string.Empty;

        /// <summary>ES: android | ios | web</summary>
        [MaxLength(10)]
        public string Platform { get; set; } = "android";

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime LastSeenAt { get; set; } = DateTime.UtcNow;
    }
}

namespace BocciaCoaching.Services.Push
{
    /// <summary>ES: Aviso pendiente de enviar como push.</summary>
    public sealed record PushItem(Guid ReceiverId, string Title, string Body, string? Kind, Guid? ReferenceId, Guid NotificationId);

    /// <summary>ES: Cola en memoria entre el guardado de una notificación y su envío push.</summary>
    public sealed class PushQueue
    {
        private readonly Channel<PushItem> _channel = Channel.CreateBounded<PushItem>(
            new BoundedChannelOptions(2000) { FullMode = BoundedChannelFullMode.DropOldest });

        public void Enqueue(PushItem item) => _channel.Writer.TryWrite(item);
        public ChannelReader<PushItem> Reader => _channel.Reader;
    }

    /// <summary>
    /// ES: Cada notificación nueva de la bandeja (tabla <c>NotificationMessage</c>) se envía también
    /// como push, sin importar qué servicio la creó. Se encola después de guardar, así el envío
    /// nunca retrasa ni hace fallar la petición.
    /// </summary>
    public sealed class PushNotificationInterceptor(PushQueue queue) : SaveChangesInterceptor
    {
        private readonly ConditionalWeakTable<DbContext, List<NotificationMessage>> _pending = new();

        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
        {
            Capture(eventData.Context);
            return base.SavingChanges(eventData, result);
        }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            Capture(eventData.Context);
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }

        public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
        {
            Flush(eventData.Context);
            return base.SavedChanges(eventData, result);
        }

        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
            CancellationToken cancellationToken = default)
        {
            Flush(eventData.Context);
            return base.SavedChangesAsync(eventData, result, cancellationToken);
        }

        public override void SaveChangesFailed(DbContextErrorEventData eventData)
        {
            if (eventData.Context != null) _pending.Remove(eventData.Context);
            base.SaveChangesFailed(eventData);
        }

        private void Capture(DbContext? context)
        {
            if (context == null) return;
            var added = context.ChangeTracker.Entries<NotificationMessage>()
                .Where(e => e.State == EntityState.Added)
                .Select(e => e.Entity)
                .ToList();
            if (added.Count == 0) return;
            _pending.AddOrUpdate(context, added);
        }

        private void Flush(DbContext? context)
        {
            if (context == null || !_pending.TryGetValue(context, out var list)) return;
            _pending.Remove(context);
            foreach (var n in list)
            {
                var title = string.IsNullOrWhiteSpace(n.Title) ? "Boccia Coaching" : n.Title!;
                queue.Enqueue(new PushItem(n.ReceiverId, title, n.Message ?? string.Empty, n.Kind, n.ReferenceId,
                    n.NotificationMessageId));
            }
        }
    }

    /// <summary>
    /// ES: Envía la cola de push con Firebase Cloud Messaging (API HTTP v1, Admin SDK) a todos los
    /// dispositivos del destinatario y borra los tokens que Firebase reporta como inválidos.
    /// Si Firebase no está configurado, solo lo registra una vez y descarta los avisos.
    /// </summary>
    public sealed class PushDispatcher(
        PushQueue queue,
        IServiceScopeFactory scopes,
        IConfiguration configuration,
        ILogger<PushDispatcher> logger) : BackgroundService
    {
        private bool _warned;

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!configuration.GetValue("Push:Enabled", true))
            {
                logger.LogInformation("Notificaciones push desactivadas (Push:Enabled = false).");
                return;
            }

            await foreach (var item in queue.Reader.ReadAllAsync(stoppingToken))
            {
                try
                {
                    await SendAsync(item, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception e)
                {
                    logger.LogWarning(e, "No se pudo enviar el push de la notificación {Id}", item.NotificationId);
                }
            }
        }

        private async Task SendAsync(PushItem item, CancellationToken ct)
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var tokens = await db.UserPushTokens.AsNoTracking()
                .Where(t => t.UserId == item.ReceiverId)
                .OrderByDescending(t => t.LastSeenAt)
                .Select(t => t.Token)
                .Take(20)
                .ToListAsync(ct);
            if (tokens.Count == 0) return;

            FirebaseMessaging messaging;
            try
            {
                messaging = FirebaseMessaging.GetMessaging(FirebaseAuthenticationService.GetOrCreateApp(configuration));
            }
            catch (Exception e)
            {
                if (!_warned) logger.LogWarning(e, "Firebase no está configurado: no se envían notificaciones push.");
                _warned = true;
                return;
            }

            var body = item.Body.Length > 240 ? item.Body[..239] + "…" : item.Body;
            var data = new Dictionary<string, string>
            {
                ["notificationId"] = item.NotificationId.ToString(),
                ["kind"] = item.Kind ?? string.Empty,
                ["referenceId"] = item.ReferenceId?.ToString() ?? string.Empty,
            };
            var webLink = configuration["Push:WebLink"];

            var message = new MulticastMessage
            {
                Tokens = tokens,
                Notification = new Notification { Title = item.Title, Body = body },
                Data = data,
                Android = new AndroidConfig
                {
                    Priority = Priority.High,
                    Notification = new AndroidNotification
                    {
                        Icon = "ic_stat_boccia",
                        Color = "#477D9E",
                        // Canal creado por la app (MainActivity): banner con sonido.
                        ChannelId = "boccia_general",
                        Tag = item.ReferenceId?.ToString(),
                    },
                },
                Apns = new ApnsConfig
                {
                    Aps = new Aps { Sound = "default" },
                },
                Webpush = new WebpushConfig
                {
                    Notification = new WebpushNotification
                    {
                        Title = item.Title,
                        Body = body,
                        Icon = "/icons/notification-icon-192.png",
                        Badge = "/icons/notification-badge-96.png",
                        Tag = item.ReferenceId?.ToString(),
                    },
                    FcmOptions = string.IsNullOrWhiteSpace(webLink) ? null : new WebpushFcmOptions { Link = webLink },
                },
            };

            var result = await messaging.SendEachForMulticastAsync(message, ct);
            if (result.FailureCount == 0) return;

            var invalid = new List<string>();
            for (var i = 0; i < result.Responses.Count; i++)
            {
                var r = result.Responses[i];
                if (r.IsSuccess) continue;
                var code = r.Exception?.MessagingErrorCode;
                if (code is MessagingErrorCode.Unregistered or MessagingErrorCode.InvalidArgument or MessagingErrorCode.SenderIdMismatch)
                    invalid.Add(tokens[i]);
                else
                    logger.LogInformation("Push no entregado ({Code}): {Message}", code, r.Exception?.Message);
            }
            if (invalid.Count > 0)
            {
                await db.UserPushTokens.Where(t => invalid.Contains(t.Token)).ExecuteDeleteAsync(ct);
                logger.LogInformation("Se borraron {Count} tokens push inválidos", invalid.Count);
            }
        }
    }

    // ── Registro de tokens ───────────────────────────────────────────────

    public sealed class RegisterPushTokenDto
    {
        [Required, MaxLength(512)]
        public string Token { get; set; } = string.Empty;

        /// <summary>ES: android | ios | web</summary>
        [MaxLength(10)]
        public string? Platform { get; set; }
    }

    public interface IPushTokenService
    {
        Task RegisterAsync(Guid userId, RegisterPushTokenDto dto, CancellationToken ct = default);
        Task RemoveAsync(Guid userId, string token, CancellationToken ct = default);
    }

    public sealed class PushTokenService(ApplicationDbContext db) : IPushTokenService
    {
        private static readonly string[] Platforms = ["android", "ios", "web"];

        public async Task RegisterAsync(Guid userId, RegisterPushTokenDto dto, CancellationToken ct = default)
        {
            var token = dto.Token.Trim();
            if (token.Length == 0) return;
            var platform = (dto.Platform ?? "").Trim().ToLowerInvariant();
            if (!Platforms.Contains(platform)) platform = "android";

            // Un token pertenece a un solo usuario: si otro inició sesión en el mismo equipo, se reasigna.
            var row = await db.UserPushTokens.FirstOrDefaultAsync(t => t.Token == token, ct);
            if (row == null)
            {
                db.UserPushTokens.Add(new UserPushToken { UserId = userId, Token = token, Platform = platform });
            }
            else
            {
                row.UserId = userId;
                row.Platform = platform;
                row.LastSeenAt = DateTime.UtcNow;
            }
            await db.SaveChangesAsync(ct);

            // Máximo 10 dispositivos por usuario: se olvidan los más viejos.
            var old = await db.UserPushTokens.Where(t => t.UserId == userId)
                .OrderByDescending(t => t.LastSeenAt).Skip(10).Select(t => t.UserPushTokenId).ToListAsync(ct);
            if (old.Count > 0)
                await db.UserPushTokens.Where(t => old.Contains(t.UserPushTokenId)).ExecuteDeleteAsync(ct);
        }

        public Task RemoveAsync(Guid userId, string token, CancellationToken ct = default) =>
            db.UserPushTokens.Where(t => t.UserId == userId && t.Token == token.Trim()).ExecuteDeleteAsync(ct);
    }
}
