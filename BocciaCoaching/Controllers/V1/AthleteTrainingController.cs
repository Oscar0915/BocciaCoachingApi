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
    /// ES: Modo entrenamiento del atleta autenticado: racha, iniciar o retomar su sesión, marcar cada
    /// ejercicio (hecho / no hecho) y terminarla. "Hoy" usa la cabecera <c>X-Time-Zone</c>.
    /// </summary>
    [Route("api/v1/me/training")]
    [Tags("Entrenamiento del atleta")]
    [Authorize]
    public sealed class AthleteTrainingController(IAthleteTrainingService service, IOptions<WellnessOptions> options) : ApiControllerBase
    {
        private TimeZoneInfo Zone => WellnessRequester.From(User, Request, options.Value).TimeZone;

        /// <summary>Racha, XP, semana actual, sesión de hoy (o en curso), próximas y recientes.</summary>
        [HttpGet("streak")]
        public async Task<ActionResult<ResponseContract<TrainingStreakDto>>> Streak(CancellationToken ct)
            => FromResult(await service.GetStreakAsync(User.GetUserId(), Zone, ct));

        /// <summary>Sesión con sus partes y ejercicios, lista para el modo entrenamiento.</summary>
        [HttpGet("sessions/{sessionId:guid}")]
        public async Task<ActionResult<ResponseContract<TrainingPlayerDto>>> Get(Guid sessionId, CancellationToken ct)
            => FromResult(await service.GetSessionAsync(User.GetUserId(), sessionId, ct));

        /// <summary>Inicia la sesión (o la retoma si ya estaba en curso) y arranca el cronómetro.</summary>
        [HttpPost("sessions/{sessionId:guid}/start")]
        public async Task<ActionResult<ResponseContract<TrainingPlayerDto>>> Start(Guid sessionId, CancellationToken ct)
            => FromResult(await service.StartAsync(User.GetUserId(), sessionId, ct));

        /// <summary>Marca un ejercicio: <c>done</c> true (lo hizo), false (no lo hizo) o null (deshacer).</summary>
        [HttpPut("sections/{sectionId:guid}")]
        public async Task<ActionResult<ResponseContract<TrainingPlayerSectionDto>>> SetSection(
            Guid sectionId, TrainingSectionResultDto dto, CancellationToken ct)
            => FromResult(await service.SetSectionAsync(User.GetUserId(), sectionId, dto, ct));

        /// <summary>Termina la sesión: devuelve el resumen, la XP ganada y la racha actualizada.</summary>
        [HttpPost("sessions/{sessionId:guid}/finish")]
        public async Task<ActionResult<ResponseContract<TrainingFinishResultDto>>> Finish(Guid sessionId, CancellationToken ct)
            => FromResult(await service.FinishAsync(User.GetUserId(), sessionId, Zone, ct));
    }
}
