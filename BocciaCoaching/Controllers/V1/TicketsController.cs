using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.BackOffice;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.BackOffice;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>ES: Tickets de soporte técnico del usuario autenticado.</summary>
    [Route("api/v1/tickets")]
    [Tags("Tickets de soporte")]
    public sealed class TicketsController(ITicketService service) : ApiControllerBase
    {
        private const string GetByIdRoute = "GetMyTicketById";
        private Guid UserId => User.GetUserId();

        /// <summary>Crea un ticket. La prioridad puede ser Baja, Media (por defecto) o Alta.</summary>
        [HttpPost]
        [ProducesResponseType(StatusCodes.Status201Created)]
        public async Task<ActionResult<ResponseContract<TicketDetailDto>>> Create(CreateTicketDto request, CancellationToken ct)
        {
            var result = await service.CreateAsync(UserId, request, ct);
            return CreatedFromResult(result, GetByIdRoute, new { ticketId = result.Data?.TicketId });
        }

        /// <summary>Mis tickets, del más reciente al más antiguo.</summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<PagedResult<TicketListItemDto>>>> GetMine([FromQuery] MyTicketsQuery query, CancellationToken ct)
            => FromResult(await service.GetMineAsync(UserId, query, ct));

        /// <summary>Detalle de un ticket propio con la conversación (sin notas internas).</summary>
        [HttpGet("{ticketId:guid}", Name = GetByIdRoute)]
        public async Task<ActionResult<ResponseContract<TicketDetailDto>>> GetMine(Guid ticketId, CancellationToken ct)
            => FromResult(await service.GetMineByIdAsync(UserId, ticketId, ct));

        /// <summary>Escribe en el ticket. Si soporte esperaba tu respuesta, el ticket vuelve a EnProgreso.</summary>
        [HttpPost("{ticketId:guid}/messages")]
        public async Task<ActionResult<ResponseContract<TicketDetailDto>>> AddMessage(Guid ticketId, TicketMessageDto request, CancellationToken ct)
            => FromResult(await service.AddRequesterMessageAsync(UserId, ticketId, request, ct));

        /// <summary>Cierra un ticket propio.</summary>
        [HttpPost("{ticketId:guid}/close")]
        public async Task<ActionResult<ResponseContract<TicketDetailDto>>> Close(Guid ticketId, CancellationToken ct)
            => FromResult(await service.CloseMineAsync(UserId, ticketId, ct));

        /// <summary>Reabre un ticket resuelto explicando qué sigue fallando.</summary>
        [HttpPost("{ticketId:guid}/reopen")]
        public async Task<ActionResult<ResponseContract<TicketDetailDto>>> Reopen(Guid ticketId, TicketMessageDto request, CancellationToken ct)
            => FromResult(await service.ReopenMineAsync(UserId, ticketId, request, ct));

        /// <summary>Descarga una imagen adjunta de un ticket propio (no incluye las de notas internas).</summary>
        [HttpGet("{ticketId:guid}/attachments/{attachmentId:guid}")]
        [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetAttachment(Guid ticketId, Guid attachmentId, CancellationToken ct)
        {
            var file = await service.GetAttachmentAsync(UserId, ticketId, attachmentId, ct);
            if (file is null)
                return NotFound(ResponseContract<object>.NotFound("El adjunto no existe."));
            Response.Headers.CacheControl = "private, max-age=86400";
            return File(file.Content, file.ContentType, file.FileName);
        }
    }
}
