using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.BackOffice;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.BackOffice;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: PQRS del usuario autenticado (peticiones, quejas, reclamos y sugerencias).
    /// Plazo de respuesta: 15 días hábiles (Ley 1755 de 2015), contados desde el día siguiente a la radicación.
    /// </summary>
    [Route("api/v1/pqrs")]
    [Tags("PQRS")]
    public sealed class PqrsController(IPqrsService service) : ApiControllerBase
    {
        private const string GetByIdRoute = "GetMyPqrsById";
        private Guid UserId => User.GetUserId();

        /// <summary>Radica una PQRS. Devuelve el número de radicado y la fecha límite de respuesta.</summary>
        [HttpPost]
        [ProducesResponseType(StatusCodes.Status201Created)]
        public async Task<ActionResult<ResponseContract<PqrsDetailDto>>> Create(CreatePqrsDto request, CancellationToken ct)
        {
            var result = await service.CreateAsync(UserId, request, ct);
            return CreatedFromResult(result, GetByIdRoute, new { pqrsId = result.Data?.PqrsId });
        }

        /// <summary>Mis PQRS, de la más reciente a la más antigua.</summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<PagedResult<PqrsListItemDto>>>> GetMine([FromQuery] MyPqrsQuery query, CancellationToken ct)
            => FromResult(await service.GetMineAsync(UserId, query, ct));

        /// <summary>Detalle de una PQRS propia con su historial (sin notas internas).</summary>
        [HttpGet("{pqrsId:guid}", Name = GetByIdRoute)]
        public async Task<ActionResult<ResponseContract<PqrsDetailDto>>> GetMine(Guid pqrsId, CancellationToken ct)
            => FromResult(await service.GetMineByIdAsync(UserId, pqrsId, ct));

        /// <summary>Agrega información o un comentario a una PQRS propia que no esté cerrada.</summary>
        [HttpPost("{pqrsId:guid}/comments")]
        public async Task<ActionResult<ResponseContract<PqrsDetailDto>>> Comment(Guid pqrsId, PqrsMessageDto request, CancellationToken ct)
            => FromResult(await service.CommentAsRequesterAsync(UserId, pqrsId, request, ct));

        /// <summary>Reabre una PQRS respondida si la respuesta no fue satisfactoria (el mensaje explica por qué).</summary>
        [HttpPost("{pqrsId:guid}/reopen")]
        public async Task<ActionResult<ResponseContract<PqrsDetailDto>>> Reopen(Guid pqrsId, PqrsMessageDto request, CancellationToken ct)
            => FromResult(await service.ReopenAsync(UserId, pqrsId, request, ct));

        /// <summary>Cierra una PQRS propia (por ejemplo, si ya no la necesita o quedó conforme).</summary>
        [HttpPost("{pqrsId:guid}/close")]
        public async Task<ActionResult<ResponseContract<PqrsDetailDto>>> Close(Guid pqrsId, CancellationToken ct)
            => FromResult(await service.CloseMineAsync(UserId, pqrsId, ct));
    }
}
