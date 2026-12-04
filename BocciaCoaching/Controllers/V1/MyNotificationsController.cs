using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Notification;
using BocciaCoaching.Services.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: Bandeja de notificaciones del usuario autenticado (campana de la app): listar,
    /// contador de no leídas, marcar como leída(s), borrar y responder invitaciones.
    /// </summary>
    [Route("api/v1/me/notifications")]
    [Tags("Notificaciones")]
    [Authorize]
    public sealed class MyNotificationsController(IMyNotificationsService service) : ApiControllerBase
    {
        /// <summary>Notificaciones, más recientes primero. <c>kind</c>: invitation, training, evaluation, feedback, planning, team, general.</summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<MyNotificationsPageDto>>> List(
            [FromQuery] bool unreadOnly = false, [FromQuery] string? kind = null,
            [FromQuery] int page = 1, [FromQuery] int pageSize = 30, CancellationToken ct = default)
            => FromResult(await service.ListAsync(User.GetUserId(), unreadOnly, kind, page, pageSize, ct));

        /// <summary>Número de notificaciones sin leer (para la campana).</summary>
        [HttpGet("unread-count")]
        public async Task<ActionResult<ResponseContract<UnreadCountDto>>> UnreadCount(CancellationToken ct)
            => FromResult(await service.UnreadCountAsync(User.GetUserId(), ct));

        [HttpPost("{id:guid}/read")]
        public async Task<ActionResult<ResponseContract<UnreadCountDto>>> Read(Guid id, CancellationToken ct)
            => FromResult(await service.MarkReadAsync(User.GetUserId(), id, ct));

        /// <summary>Marca todas como leídas (las invitaciones pendientes siguen esperando respuesta).</summary>
        [HttpPost("read-all")]
        public async Task<ActionResult<ResponseContract<UnreadCountDto>>> ReadAll(CancellationToken ct)
            => FromResult(await service.MarkAllReadAsync(User.GetUserId(), ct));

        /// <summary>Quita la notificación de la bandeja.</summary>
        [HttpDelete("{id:guid}")]
        public async Task<ActionResult<ResponseContract<UnreadCountDto>>> Delete(Guid id, CancellationToken ct)
            => FromResult(await service.DeleteAsync(User.GetUserId(), id, ct));

        [HttpPost("{id:guid}/accept")]
        public async Task<ActionResult<ResponseContract<MyNotificationDto>>> Accept(Guid id, CancellationToken ct)
            => FromResult(await service.AcceptInvitationAsync(User.GetUserId(), id, ct));

        [HttpPost("{id:guid}/decline")]
        public async Task<ActionResult<ResponseContract<MyNotificationDto>>> Decline(Guid id, CancellationToken ct)
            => FromResult(await service.DeclineInvitationAsync(User.GetUserId(), id, ct));
    }
}
