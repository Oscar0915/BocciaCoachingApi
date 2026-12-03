using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Profile;
using BocciaCoaching.Services.Profile;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>ES: Foto de perfil del usuario autenticado.</summary>
    [Route("api/v1/me/photo")]
    [Tags("Perfil")]
    [Authorize]
    public sealed class ProfilePhotoController(IProfilePhotoService service) : ApiControllerBase
    {
        /// <summary>Sube o reemplaza la foto (data URL o base64; PNG, JPEG o WebP, máx. 2 MB).</summary>
        [HttpPut]
        [RequestSizeLimit(4_000_000)]
        public async Task<ActionResult<ResponseContract<ProfilePhotoDto>>> Save(SaveProfilePhotoDto dto, CancellationToken ct)
            => FromResult(await service.SaveAsync(User.GetUserId(), dto, ct));

        /// <summary>Quita la foto de perfil (la app vuelve a mostrar las iniciales).</summary>
        [HttpDelete]
        public async Task<ActionResult<ResponseContract<bool>>> Delete(CancellationToken ct)
            => FromResult(await service.DeleteAsync(User.GetUserId(), ct));
    }
}
