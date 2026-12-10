using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Profile;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: Verificación del perfil del usuario autenticado: envía su documento, una selfie y el soporte
    /// de su rol deportivo; el equipo de Boccia Coaching la revisa en el back office.
    /// </summary>
    [Route("api/v1/me/verification")]
    [Tags("Verificación de perfil")]
    [Authorize]
    public sealed class ProfileVerificationController(IProfileVerificationService service) : ApiControllerBase
    {
        /// <summary>Estado de la verificación y entrenadores verificados que pueden avalarlo.</summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<MyVerificationDto>>> Get(CancellationToken ct)
            => FromResult(await service.GetMineAsync(User.GetUserId(), ct));

        /// <summary>Envía la solicitud (reemplaza una abierta). Archivos en base64, máximo 6 MB cada uno.</summary>
        [HttpPost]
        [RequestSizeLimit(40_000_000)]
        public async Task<ActionResult<ResponseContract<MyVerificationDto>>> Submit(SubmitVerificationDto dto, CancellationToken ct)
            => FromResult(await service.SubmitAsync(User.GetUserId(), dto, ct));

        /// <summary>Cancela la solicitud abierta y borra sus archivos.</summary>
        [HttpDelete]
        public async Task<ActionResult<ResponseContract<MyVerificationDto>>> Cancel(CancellationToken ct)
            => FromResult(await service.CancelAsync(User.GetUserId(), ct));
    }

    /// <summary>ES: Avales del entrenador verificado a sus atletas.</summary>
    [Route("api/v1/coach/verification/endorsements")]
    [Tags("Verificación de perfil")]
    [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin)]
    public sealed class CoachEndorsementsController(IProfileVerificationService service) : ApiControllerBase
    {
        /// <summary>Atletas que le pidieron un aval y esperan su respuesta.</summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<List<EndorsementRequestDto>>>> List(CancellationToken ct)
            => FromResult(await service.EndorsementsAsync(User.GetUserId(), ct));

        /// <summary>Responde: es (o no es) su atleta.</summary>
        [HttpPost("{verificationId:guid}")]
        public async Task<ActionResult<ResponseContract<bool>>> Endorse(Guid verificationId, EndorseDto dto, CancellationToken ct)
            => FromResult(await service.EndorseAsync(User.GetUserId(), verificationId, dto.Accept, ct));
    }
}

namespace BocciaCoaching.Controllers.V1.Admin
{
    /// <summary>ES: Revisión de las verificaciones de perfil en el back office.</summary>
    [Route("api/v1/admin/verifications")]
    [Tags("Back office · Verificaciones")]
    [Authorize(Roles = AuthRoles.Admin)]
    public sealed class AdminVerificationsController(IProfileVerificationService service) : ApiControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<ResponseContract<PagedResult<AdminVerificationListItemDto>>>> Search(
            [FromQuery] AdminVerificationQuery query, CancellationToken ct)
            => FromResult(await service.AdminSearchAsync(query, ct));

        [HttpGet("pending-count")]
        public async Task<ActionResult<ResponseContract<int>>> PendingCount(CancellationToken ct)
            => FromResult(await service.AdminPendingCountAsync(ct));

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<ResponseContract<AdminVerificationDetailDto>>> Get(Guid id, CancellationToken ct)
            => FromResult(await service.AdminGetAsync(id, ct));

        /// <summary>Contenido de un archivo (base64) mientras la solicitud está en revisión.</summary>
        [HttpGet("{id:guid}/files/{fileId:guid}")]
        public async Task<ActionResult<ResponseContract<AdminVerificationFileContentDto>>> File(Guid id, Guid fileId, CancellationToken ct)
            => FromResult(await service.AdminFileAsync(id, fileId, ct));

        [HttpPost("{id:guid}/approve")]
        public async Task<ActionResult<ResponseContract<AdminVerificationDetailDto>>> Approve(Guid id, AdminVerificationDecisionDto dto, CancellationToken ct)
            => FromResult(await service.AdminDecideAsync(id, User.GetUserId(), "approved", dto, ct));

        [HttpPost("{id:guid}/reject")]
        public async Task<ActionResult<ResponseContract<AdminVerificationDetailDto>>> Reject(Guid id, AdminVerificationDecisionDto dto, CancellationToken ct)
            => FromResult(await service.AdminDecideAsync(id, User.GetUserId(), "rejected", dto, ct));

        [HttpPost("{id:guid}/more-info")]
        public async Task<ActionResult<ResponseContract<AdminVerificationDetailDto>>> MoreInfo(Guid id, AdminVerificationDecisionDto dto, CancellationToken ct)
            => FromResult(await service.AdminDecideAsync(id, User.GetUserId(), "more_info", dto, ct));
    }
}
