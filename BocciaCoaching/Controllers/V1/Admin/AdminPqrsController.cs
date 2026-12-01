using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.BackOffice;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.BackOffice;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1.Admin
{
    /// <summary>ES: Back office — gestión de PQRS. Roles Admin y Support.</summary>
    [Route("api/v1/admin/pqrs")]
    [Tags("Back office · PQRS")]
    [Authorize(Roles = AuthRoles.BackOffice)]
    public sealed class AdminPqrsController(IPqrsService service) : ApiControllerBase
    {
        private Guid ActorId => User.GetUserId();

        /// <summary>Bandeja de PQRS con filtros (estado, tipo, asignado, vencidas, búsqueda) y paginación.</summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<PagedResult<PqrsListItemDto>>>> Search([FromQuery] PqrsQuery query, CancellationToken ct)
            => FromResult(await service.SearchAsync(query, ct));

        /// <summary>Detalle con el historial completo, incluidas las notas internas.</summary>
        [HttpGet("{pqrsId:guid}")]
        public async Task<ActionResult<ResponseContract<PqrsDetailDto>>> Get(Guid pqrsId, CancellationToken ct)
            => FromResult(await service.GetAsync(pqrsId, ct));

        /// <summary>Asigna la PQRS a un Admin o Support (null la deja sin asignar). Si estaba Radicada pasa a EnTramite.</summary>
        [HttpPut("{pqrsId:guid}/assign")]
        public async Task<ActionResult<ResponseContract<PqrsDetailDto>>> Assign(Guid pqrsId, AssignCaseDto request, CancellationToken ct)
            => FromResult(await service.AssignAsync(ActorId, pqrsId, request, ct));

        /// <summary>Cambia el estado (EnTramite o Cerrada; también reabrir). Notifica al solicitante.</summary>
        [HttpPut("{pqrsId:guid}/status")]
        public async Task<ActionResult<ResponseContract<PqrsDetailDto>>> ChangeStatus(Guid pqrsId, PqrsChangeStatusDto request, CancellationToken ct)
            => FromResult(await service.ChangeStatusAsync(ActorId, pqrsId, request, ct));

        /// <summary>Responde formalmente la PQRS: queda Respondida y se envía la respuesta por correo.</summary>
        [HttpPost("{pqrsId:guid}/respond")]
        public async Task<ActionResult<ResponseContract<PqrsDetailDto>>> Respond(Guid pqrsId, PqrsRespondDto request, CancellationToken ct)
            => FromResult(await service.RespondAsync(ActorId, pqrsId, request, ct));

        /// <summary>Agrega una nota interna (por defecto) o un comentario visible para el solicitante.</summary>
        [HttpPost("{pqrsId:guid}/comments")]
        public async Task<ActionResult<ResponseContract<PqrsDetailDto>>> Comment(Guid pqrsId, PqrsStaffCommentDto request, CancellationToken ct)
            => FromResult(await service.CommentAsStaffAsync(ActorId, pqrsId, request, ct));
    }
}
