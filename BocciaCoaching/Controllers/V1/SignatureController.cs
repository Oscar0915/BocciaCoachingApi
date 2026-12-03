using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Signature;
using BocciaCoaching.Services.Signature;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>ES: Firma del usuario autenticado para los informes en PDF.</summary>
    [Route("api/v1/me/signature")]
    [Tags("Firma para informes")]
    [Authorize]
    public sealed class SignatureController(IUserSignatureService service) : ApiControllerBase
    {
        /// <summary>Firma guardada (404 si no hay).</summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<UserSignatureDto>>> Get(CancellationToken ct)
            => FromResult(await service.GetAsync(User.GetUserId(), ct));

        /// <summary>Guarda o reemplaza la firma (data URL PNG o JPEG, máx. 400 KB).</summary>
        [HttpPut]
        [RequestSizeLimit(1_000_000)]
        public async Task<ActionResult<ResponseContract<UserSignatureDto>>> Save(SaveUserSignatureDto dto, CancellationToken ct)
            => FromResult(await service.SaveAsync(User.GetUserId(), dto, ct));

        /// <summary>Elimina la firma.</summary>
        [HttpDelete]
        public async Task<ActionResult<ResponseContract<bool>>> Delete(CancellationToken ct)
            => FromResult(await service.DeleteAsync(User.GetUserId(), ct));
    }
}
