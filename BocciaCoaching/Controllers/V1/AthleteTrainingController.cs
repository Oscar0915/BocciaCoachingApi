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
            => FromResult(await service.GetSessionAsync(User.GetUserId(), sessionId, Zone, ct));

        /// <summary>
        /// Inicia la sesión (o la retoma si ya estaba en curso) y arranca el cronómetro. Solo la sesión
        /// de hoy; si el equipo lo exige, el cuerpo debe traer la ubicación del atleta.
        /// </summary>
        [HttpPost("sessions/{sessionId:guid}/start")]
        public async Task<ActionResult<ResponseContract<TrainingPlayerDto>>> Start(
            Guid sessionId, [FromBody] StartTrainingDto? dto, CancellationToken ct)
            => FromResult(await service.StartAsync(User.GetUserId(), sessionId, dto ?? new StartTrainingDto(), Zone, ct));

        /// <summary>Marca un ejercicio: <c>done</c> true (lo hizo), false (no lo hizo) o null (deshacer).</summary>
        [HttpPut("sections/{sectionId:guid}")]
        public async Task<ActionResult<ResponseContract<TrainingPlayerSectionDto>>> SetSection(
            Guid sectionId, TrainingSectionResultDto dto, CancellationToken ct)
            => FromResult(await service.SetSectionAsync(User.GetUserId(), sectionId, dto, ct));

        /// <summary>
        /// Termina la sesión con la retroalimentación del atleta (esfuerzo 1-10, cómo se sintió 1-5,
        /// comentario). Devuelve el resumen, los aciertos, la XP ganada y la racha actualizada.
        /// </summary>
        [HttpPost("sessions/{sessionId:guid}/finish")]
        public async Task<ActionResult<ResponseContract<TrainingFinishResultDto>>> Finish(
            Guid sessionId, [FromBody] FinishTrainingDto? dto, CancellationToken ct)
            => FromResult(await service.FinishAsync(User.GetUserId(), sessionId, dto ?? new FinishTrainingDto(), Zone, ct));

        /// <summary>Sube una foto de evidencia (máximo 4 por sesión).</summary>
        [HttpPost("sessions/{sessionId:guid}/photos")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(10 * 1024 * 1024)]
        public async Task<ActionResult<ResponseContract<TrainingPlayerDto>>> UploadPhoto(
            Guid sessionId, IFormFile file, CancellationToken ct)
            => FromResult(await service.UploadPhotoAsync(User.GetUserId(), sessionId, file, Zone, ct));

        /// <summary>RPE (0-10) del atleta al terminar un bloque de la sesión.</summary>
        [HttpPut("parts/{partId:guid}/rpe")]
        public async Task<ActionResult<ResponseContract<TrainingPlayerDto>>> SetPartRpe(
            Guid partId, PartRpeDto dto, CancellationToken ct)
            => FromResult(await service.SetPartRpeAsync(User.GetUserId(), partId, dto, Zone, ct));

        /// <summary>Foto de evidencia de un bloque (una por bloque; la nueva reemplaza a la anterior).</summary>
        [HttpPost("parts/{partId:guid}/photo")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(10 * 1024 * 1024)]
        public async Task<ActionResult<ResponseContract<TrainingPlayerDto>>> UploadPartPhoto(
            Guid partId, IFormFile file, CancellationToken ct)
            => FromResult(await service.UploadPartPhotoAsync(User.GetUserId(), partId, file, Zone, ct));

        [HttpDelete("parts/{partId:guid}/photo")]
        public async Task<ActionResult<ResponseContract<TrainingPlayerDto>>> DeletePartPhoto(Guid partId, CancellationToken ct)
            => FromResult(await service.DeletePartPhotoAsync(User.GetUserId(), partId, Zone, ct));

        /// <summary>Borra la foto de evidencia de la posición indicada (1-4).</summary>
        /// <summary>ES: Cambia el orden de los bloques (antes de empezar o mientras se hace).</summary>
        [HttpPut("sessions/{sessionId:guid}/order")]
        public async Task<ActionResult<ResponseContract<TrainingPlayerDto>>> SetOrder(Guid sessionId, PartOrderDto dto, CancellationToken ct)
            => FromResult(await service.SetOrderAsync(User.GetUserId(), sessionId, dto, Zone, ct));

        /// <summary>ES: Pausa o reanuda el cronómetro de la sesión.</summary>
        [HttpPost("sessions/{sessionId:guid}/pause")]
        public async Task<ActionResult<ResponseContract<TrainingPlayerDto>>> Pause(Guid sessionId, CancellationToken ct)
            => FromResult(await service.PauseAsync(User.GetUserId(), sessionId, true, Zone, ct));

        [HttpPost("sessions/{sessionId:guid}/resume")]
        public async Task<ActionResult<ResponseContract<TrainingPlayerDto>>> Resume(Guid sessionId, CancellationToken ct)
            => FromResult(await service.PauseAsync(User.GetUserId(), sessionId, false, Zone, ct));

        [HttpDelete("sessions/{sessionId:guid}/photos/{slot:int}")]
        public async Task<ActionResult<ResponseContract<TrainingPlayerDto>>> DeletePhoto(Guid sessionId, int slot, CancellationToken ct)
            => FromResult(await service.DeletePhotoAsync(User.GetUserId(), sessionId, slot, Zone, ct));
    }
}
