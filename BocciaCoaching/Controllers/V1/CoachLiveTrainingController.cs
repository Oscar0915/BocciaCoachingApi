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

        /// <summary>Sesiones de hoy: en curso, sin iniciar y terminadas.</summary>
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

        /// <summary>Hora programada de una sesión ("HH:mm"); sirve para ordenar varias sesiones del mismo día.</summary>
        [HttpPut("sessions/{sessionId:guid}/time")]
        public async Task<ActionResult<ResponseContract<SessionTimeDto>>> Time(Guid sessionId, SessionTimeDto dto, CancellationToken ct)
            => FromResult(await service.SetTimeAsync(User.GetUserId(), sessionId, dto, ct));

        /// <summary>Aciertos de una tanda contados por el entrenador (0 a los lanzamientos de la tanda). Null los borra.</summary>
        [HttpPut("live-trainings/sections/{sectionId:guid}/hits")]
        public async Task<ActionResult<ResponseContract<LiveSectionDto>>> CoachHits(Guid sectionId, CoachHitsDto dto, CancellationToken ct)
            => FromResult(await service.SetCoachHitsAsync(User.GetUserId(), sectionId, dto, ct));

        /// <summary>Intensidad que el entrenador espera de una sesión programada (RPE 0-10). Solo antes de que el atleta la inicie.</summary>
        [HttpPut("sessions/{sessionId:guid}/planned-rpe")]
        public async Task<ActionResult<ResponseContract<PlannedRpeDto>>> PlannedRpe(Guid sessionId, PlannedRpeDto dto, CancellationToken ct)
            => FromResult(await service.SetPlannedRpeAsync(User.GetUserId(), sessionId, dto, ct));

        /// <summary>Calibración de la intensidad de un atleta: esperada por el entrenador vs. RPE del atleta (por defecto, 180 días).</summary>
        [HttpGet("athletes/{athleteId:guid}/intensity-calibration")]
        public async Task<ActionResult<ResponseContract<IntensityCalibrationDto>>> AthleteCalibration(
            Guid athleteId, [FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
            => FromResult(await service.CalibrationAsync(User.GetUserId(), athleteId, null, from, to, ct));

        /// <summary>Calibración de la intensidad del equipo, con el detalle por atleta.</summary>
        [HttpGet("teams/{teamId:guid}/intensity-calibration")]
        public async Task<ActionResult<ResponseContract<IntensityCalibrationDto>>> TeamCalibration(
            Guid teamId, [FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
            => FromResult(await service.CalibrationAsync(User.GetUserId(), null, teamId, from, to, ct));

        /// <summary>Atleta vs. entrenador por componente entre <c>from</c> y <c>to</c> (por defecto, los últimos 90 días).</summary>
        [HttpGet("athletes/{athleteId:guid}/rating-comparison")]
        public async Task<ActionResult<ResponseContract<RatingComparisonDto>>> Comparison(
            Guid athleteId, [FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
            => FromResult(await service.ComparisonAsync(User.GetUserId(), athleteId, from, to, ct));
    }
}
