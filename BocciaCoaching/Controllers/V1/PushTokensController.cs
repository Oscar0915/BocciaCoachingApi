using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Push;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: Tokens de Firebase Cloud Messaging de los dispositivos del usuario autenticado.
    /// La app registra el suyo al iniciar sesión y lo borra al cerrarla.
    /// </summary>
    [Route("api/v1/me/push-tokens")]
    [Tags("Notificaciones")]
    [Authorize]
    public sealed class MyPushTokensController(IPushTokenService service) : ApiControllerBase
    {
        [HttpPost]
        public async Task<ActionResult<ResponseContract<bool>>> Register(RegisterPushTokenDto dto, CancellationToken ct)
        {
            await service.RegisterAsync(User.GetUserId(), dto, ct);
            return FromResult(ResponseContract<bool>.Ok(true, "Dispositivo registrado para notificaciones."));
        }

        /// <summary>`DELETE ?token=...`: deja de enviar push a este dispositivo.</summary>
        [HttpDelete]
        public async Task<ActionResult<ResponseContract<bool>>> Remove([FromQuery] string token, CancellationToken ct)
        {
            if (!string.IsNullOrWhiteSpace(token))
                await service.RemoveAsync(User.GetUserId(), token, ct);
            return FromResult(ResponseContract<bool>.Ok(true));
        }
    }
}
