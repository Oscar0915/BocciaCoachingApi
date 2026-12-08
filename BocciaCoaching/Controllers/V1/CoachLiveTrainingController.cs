using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Session;
using BocciaCoaching.Services.Training;
using BocciaCoaching.Services.Wellness;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: Seguimiento en vivo de los entrenamientos de los atletas del entrenador, su calificación por
    /// bloque y la comparación atleta vs. entrenador. "Hoy" usa la cabecera <c>X-Time-Zone</c>.
    /// La app consulta el tablero y el detalle cada pocos segundos.
    /// </summary>
    [Route("api/v1/coach")]
    [Tags("Entrenamiento en vivo")]
    [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin)]
    public sealed class CoachLiveTrainingController(ILiveTrainingService service, IOptions<WellnessOptions> options) : ApiControllerBase
    {
        private TimeZoneInfo Zone => WellnessRequester.From(User, Request, options.Value).TimeZone;

        /// <summary>Sesiones en curso, las de hoy sin iniciar y las terminadas en las últimas 12 horas.</summary>
        [HttpGet("live-trainings")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<ActionResult<ResponseContract<List<LiveTrainingSummaryDto>>>> Board(CancellationToken ct)
            => FromResult(await service.BoardAsync(User.GetUserId(), Zone, ct));

        /// <summary>Detalle en vivo de una sesión: bloques, ejercicios, lo que reporta el atleta y la calificación del entrenador.</summary>
        [HttpGet("live-trainings/{sessionId:guid}")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<ActionResult<ResponseContract<LiveTrainingDto>>> Get(Guid sessionId, CancellationToken ct)
            => FromResult(await service.GetAsync(User.GetUserId(), sessionId, Zone, ct));

        /// <summary>Califica un bloque: RPE observado (0-10), calidad de ejecución (1-5) y nota. Todo en null la borra.</summary>
        [HttpPut("live-trainings/parts/{partId:guid}/rating")]
        public async Task<ActionResult<ResponseContract<LivePartDto>>> Rate(Guid partId, CoachPartRatingDto dto, CancellationToken ct)
            => FromResult(await service.RateAsync(User.GetUserId(), partId, dto, ct));

        /// <summary>Atleta vs. entrenador por componente entre <c>from</c> y <c>to</c> (por defecto, los últimos 90 días).</summary>
        [HttpGet("athletes/{athleteId:guid}/rating-comparison")]
        public async Task<ActionResult<ResponseContract<RatingComparisonDto>>> Comparison(
            Guid athleteId, [FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
            => FromResult(await service.ComparisonAsync(User.GetUserId(), athleteId, from, to, ct));
    }
}
