using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.BackOffice;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.BackOffice;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1.Admin
{
    /// <summary>ES: Back office — gestión de tickets de soporte. Roles Admin y Support.</summary>
    [Route("api/v1/admin/tickets")]
    [Tags("Back office · Tickets")]
    [Authorize(Roles = AuthRoles.BackOffice)]
    public sealed class AdminTicketsController(ITicketService service) : ApiControllerBase
    {
        private Guid ActorId => User.GetUserId();

        /// <summary>Bandeja de tickets con filtros (estado, prioridad, categoría, asignado, SLA vencido, búsqueda).</summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<PagedResult<TicketListItemDto>>>> Search([FromQuery] TicketQuery query, CancellationToken ct)
            => FromResult(await service.SearchAsync(query, ct));

        /// <summary>Detalle con toda la conversación, incluidas las notas internas.</summary>
        [HttpGet("{ticketId:guid}")]
        public async Task<ActionResult<ResponseContract<TicketDetailDto>>> Get(Guid ticketId, CancellationToken ct)
            => FromResult(await service.GetAsync(ticketId, ct));

        /// <summary>Asigna el ticket a un Admin o Support (null lo deja sin asignar).</summary>
        [HttpPut("{ticketId:guid}/assign")]
        public async Task<ActionResult<ResponseContract<TicketDetailDto>>> Assign(Guid ticketId, AssignCaseDto request, CancellationToken ct)
            => FromResult(await service.AssignAsync(ActorId, ticketId, request, ct));

        /// <summary>Cambia el estado (con mensaje opcional visible para el usuario). Notifica por correo.</summary>
        [HttpPut("{ticketId:guid}/status")]
        public async Task<ActionResult<ResponseContract<TicketDetailDto>>> ChangeStatus(Guid ticketId, TicketChangeStatusDto request, CancellationToken ct)
            => FromResult(await service.ChangeStatusAsync(ActorId, ticketId, request, ct));

        /// <summary>Cambia la prioridad y recalcula el SLA desde la fecha de creación.</summary>
        [HttpPut("{ticketId:guid}/priority")]
        public async Task<ActionResult<ResponseContract<TicketDetailDto>>> ChangePriority(Guid ticketId, TicketChangePriorityDto request, CancellationToken ct)
            => FromResult(await service.ChangePriorityAsync(ActorId, ticketId, request, ct));

        /// <summary>Responde al usuario (se le envía por correo) o agrega una nota interna. Puede cambiar el estado en el mismo paso.</summary>
        [HttpPost("{ticketId:guid}/messages")]
        public async Task<ActionResult<ResponseContract<TicketDetailDto>>> Reply(Guid ticketId, TicketStaffReplyDto request, CancellationToken ct)
            => FromResult(await service.ReplyAsync(ActorId, ticketId, request, ct));

        /// <summary>Descarga una imagen adjunta del ticket (incluidas las de notas internas).</summary>
        [HttpGet("{ticketId:guid}/attachments/{attachmentId:guid}")]
        [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetAttachment(Guid ticketId, Guid attachmentId, CancellationToken ct)
        {
            var file = await service.GetAttachmentAsync(null, ticketId, attachmentId, ct);
            if (file is null)
                return NotFound(ResponseContract<object>.NotFound("El adjunto no existe."));
            Response.Headers.CacheControl = "private, max-age=86400";
            return File(file.Content, file.ContentType, file.FileName);
        }
    }
}
