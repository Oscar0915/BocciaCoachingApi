using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Statistic;
using BocciaCoaching.Services.Statistics;
using BocciaCoaching.Services.Wellness;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>ES: "Mi resumen" para la pantalla de inicio del atleta.</summary>
    [Route("api/v1/me/home-summary")]
    [Tags("Atleta")]
    [Authorize]
    public sealed class AthleteHomeController(IAthleteHomeService service, IOptions<WellnessOptions> options, TimeProvider time)
        : ApiControllerBase
    {
        /// <summary>Sesiones de hoy, semana, mes, bienestar de 14 días, pruebas y próximo evento. "Hoy" con <c>X-Time-Zone</c>.</summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<AthleteHomeSummaryDto>>> Get(CancellationToken ct)
        {
            var zone = WellnessRequester.From(User, Request, options.Value).TimeZone;
            var today = TimeZoneInfo.ConvertTime(time.GetUtcNow(), zone).Date;
            return FromResult(await service.GetAsync(User.GetUserId(), today, ct));
        }
    }
}
