using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Reminders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: Recordatorios automáticos del usuario: la sesión programada (una hora antes)
    /// y el bienestar diario (a la hora que elija).
    /// </summary>
    [Route("api/v1/me/reminders")]
    [Tags("Notificaciones")]
    [Authorize]
    public sealed class RemindersController(IReminderSettingsService service) : ApiControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<ResponseContract<ReminderSettingsDto>>> Get(CancellationToken ct)
            => FromResult(await service.GetAsync(User.GetUserId(), ct));

        [HttpPut]
        public async Task<ActionResult<ResponseContract<ReminderSettingsDto>>> Save(ReminderSettingsDto dto, CancellationToken ct)
            => FromResult(await service.SaveAsync(User.GetUserId(), dto, ct));
    }
}
