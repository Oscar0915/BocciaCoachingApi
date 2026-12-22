using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Organizations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>ES: Avisos de la entidad a sus miembros, desde la app (rol entidad).</summary>
    [ApiController]
    [Route("api/v1/organizations/{orgId:guid}/announcements")]
    [Authorize]
    [Produces("application/json")]
    public sealed class OrgAnnouncementsController(IOrgAnnouncementService service) : ApiControllerBase
    {
        /// <summary>Los últimos avisos enviados por la entidad.</summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<List<OrgAnnouncementDto>>>> List(Guid orgId, CancellationToken ct)
            => FromResult(await service.ListAsync(User.GetUserId(), orgId, ct));

        /// <summary>Cuántas personas recibirían el aviso (audience: all | coaches | athletes).</summary>
        [HttpGet("recipients")]
        public async Task<ActionResult<ResponseContract<int>>> Recipients(Guid orgId, [FromQuery] string audience = "all", CancellationToken ct = default)
            => FromResult(await service.CountRecipientsAsync(User.GetUserId(), orgId, audience, ct));

        /// <summary>Envía el aviso: notificación en la bandeja de cada miembro y push automático.</summary>
        [HttpPost]
        public async Task<ActionResult<ResponseContract<OrgAnnouncementDto>>> Send(Guid orgId, SendOrgAnnouncementDto dto, CancellationToken ct)
            => FromResult(await service.SendAsync(User.GetUserId(), orgId, dto, ct));
    }
}
