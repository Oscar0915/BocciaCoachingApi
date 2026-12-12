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
    /// <summary>
    /// ES: Resumen transversal del equipo (Estadísticas › Resumen): entrenamiento, bienestar y
    /// pruebas en un período. Solo el entrenador del equipo o un administrador.
    /// </summary>
    [Route("api/v1/teams")]
    [Tags("Estadísticas")]
    [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin)]
    public sealed class TeamOverviewController(
        ITeamOverviewService service, IAccessGuard access, IOptions<WellnessOptions> options, TimeProvider time) : ApiControllerBase
    {
        /// <summary>
        /// <c>days</c>: 30, 90, 180 o 365 hasta hoy; o un rango con <c>from</c> y <c>to</c>
        /// (yyyy-MM-dd, hasta 2 años; <c>to</c> no puede pasar de hoy). "Hoy" se calcula con la
        /// cabecera <c>X-Time-Zone</c>.
        /// </summary>
        [HttpGet("{teamId:guid}/overview")]
        public async Task<ActionResult<ResponseContract<TeamStatsOverviewDto>>> Get(
            Guid teamId, [FromQuery] int days = 90, [FromQuery] DateTime? from = null, [FromQuery] DateTime? to = null,
            CancellationToken ct = default)
        {
            if (!await access.CanViewTeamAsync(User, teamId, ct)) return this.Denied<TeamStatsOverviewDto>();
            var zone = WellnessRequester.From(User, Request, options.Value).TimeZone;
            var today = TimeZoneInfo.ConvertTime(time.GetUtcNow(), zone).Date;
            if (from.HasValue || to.HasValue)
            {
                var end = (to ?? today).Date;
                if (end > today) end = today;
                return FromResult(await service.GetRangeAsync(teamId, (from ?? end.AddDays(-89)).Date, end, ct));
            }
            return FromResult(await service.GetAsync(teamId, days, today, ct));
        }
    }
}
