using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Planning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: Macro compartido del atleta: quién lo edita, sus entrenadores, solicitudes de cambio y el chat
    /// del macro (en vivo con espera larga: GET comments?after=...&amp;wait=25).
    /// </summary>
    [Route("api/v1/macrocycles")]
    [Tags("Macro compartido")]
    [Authorize]
    public sealed class MacrocycleCollabController(IMacrocycleCollabService service) : ApiControllerBase
    {
        private Guid Me => User.GetUserId();

        [HttpGet("{id:guid}/collab")]
        public async Task<ActionResult<ResponseContract<MacroCollabDto>>> Get(Guid id, CancellationToken ct)
            => FromResult(await service.GetAsync(Me, id, ct));

        [HttpGet("{id:guid}/change-requests")]
        public async Task<ActionResult<ResponseContract<List<ChangeRequestDto>>>> Requests(Guid id, CancellationToken ct)
            => FromResult(await service.RequestsAsync(Me, id, ct));

        [HttpPost("{id:guid}/change-requests")]
        public async Task<ActionResult<ResponseContract<ChangeRequestDto>>> CreateRequest(Guid id, CreateChangeRequestDto dto, CancellationToken ct)
            => FromResult(await service.CreateRequestAsync(Me, id, dto, ct));

        /// <summary>Quien edita acepta (se aplica sola si se puede) o rechaza con motivo.</summary>
        [HttpPost("change-requests/{requestId:guid}/decide")]
        public async Task<ActionResult<ResponseContract<ChangeRequestDto>>> Decide(Guid requestId, DecideChangeRequestDto dto, CancellationToken ct)
            => FromResult(await service.DecideAsync(Me, requestId, dto, ct));

        /// <summary>Quien la envió la retira mientras está pendiente.</summary>
        [HttpDelete("change-requests/{requestId:guid}")]
        public async Task<ActionResult<ResponseContract<bool>>> Cancel(Guid requestId, CancellationToken ct)
            => FromResult(await service.CancelRequestAsync(Me, requestId, ct));

        /// <summary>
        /// Mensajes del chat. Sin <c>after</c>: los últimos 200. Con <c>after</c> y <c>wait</c> (hasta 25 s):
        /// espera a que llegue algo nuevo y responde apenas llega (o vacío al cumplirse el tiempo).
        /// </summary>
        [HttpGet("{id:guid}/comments")]
        public async Task<ActionResult<ResponseContract<MacroCommentsPageDto>>> Comments(
            Guid id, [FromQuery] DateTime? after, [FromQuery] int wait, CancellationToken ct)
            => FromResult(await service.CommentsAsync(Me, id,
                after?.ToUniversalTime(), wait, ct));

        [HttpPost("{id:guid}/comments")]
        public async Task<ActionResult<ResponseContract<MacroCommentDto>>> Post(Guid id, PostCommentDto dto, CancellationToken ct)
            => FromResult(await service.PostCommentAsync(Me, id, dto, ct));

        /// <summary>Quien edita le ofrece la edición a otro entrenador del atleta.</summary>
        [HttpPost("{id:guid}/transfer")]
        public async Task<ActionResult<ResponseContract<MacroCollabDto>>> Offer(Guid id, TransferEditDto dto, CancellationToken ct)
            => FromResult(await service.OfferEditAsync(Me, id, dto.ToCoachId, ct));

        [HttpPost("{id:guid}/transfer/respond")]
        public async Task<ActionResult<ResponseContract<MacroCollabDto>>> Respond(Guid id, RespondTransferDto dto, CancellationToken ct)
            => FromResult(await service.RespondEditAsync(Me, id, dto.Accept, ct));

        [HttpPost("{id:guid}/archive")]
        public async Task<ActionResult<ResponseContract<MacroCollabDto>>> Archive(Guid id, CancellationToken ct)
            => FromResult(await service.ArchiveAsync(Me, id, true, ct));

        [HttpPost("{id:guid}/activate")]
        public async Task<ActionResult<ResponseContract<MacroCollabDto>>> Activate(Guid id, CancellationToken ct)
            => FromResult(await service.ArchiveAsync(Me, id, false, ct));
    }
}
