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
    /// ES: El entrenador conduce la sesión de un atleta desde su dispositivo (cuando el atleta no tiene uno):
    /// la inicia, marca cada tanda con sus aciertos, registra el RPE de cada bloque, sube fotos y la termina.
    /// Usa el mismo modo entrenamiento del atleta, así que el atleta puede retomarla desde su app donde el
    /// entrenador la deje (y viceversa). Sin ubicación obligatoria ni ritmo mínimo por tanda.
    /// </summary>
    [Route("api/v1/coach/training")]
    [Tags("Entrenamiento conducido por el entrenador")]
    [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin)]
    public sealed class CoachTrainingController(
        IAthleteTrainingService training,
        ILiveTrainingService live,
        IOptions<WellnessOptions> options) : ApiControllerBase
    {
        private TimeZoneInfo Zone => WellnessRequester.From(User, Request, options.Value).TimeZone;

        /// <summary>ES: Resuelve el atleta (si es de los atletas del entrenador) y ejecuta la acción en su nombre.</summary>
        private async Task<ActionResult<ResponseContract<T>>> AsAthlete<T>(
            Guid? sessionId, Guid? partId, Guid? sectionId,
            Func<Guid, Task<ResponseContract<T>>> run, CancellationToken ct)
        {
            var coachId = User.GetUserId();
            var athleteId = await live.AthleteForAsync(coachId, sessionId, partId, sectionId, ct);
            if (athleteId is null)
                return FromResult(ResponseContract<T>.NotFound("La sesión no existe o no es de tus atletas."));
            training.CoachActorId = coachId;
            return FromResult(await run(athleteId.Value));
        }

        [HttpGet("sessions/{sessionId:guid}")]
        public Task<ActionResult<ResponseContract<TrainingPlayerDto>>> Get(Guid sessionId, CancellationToken ct)
            => AsAthlete(sessionId, null, null, a => training.GetSessionAsync(a, sessionId, Zone, ct), ct);

        [HttpPost("sessions/{sessionId:guid}/start")]
        public Task<ActionResult<ResponseContract<TrainingPlayerDto>>> Start(
            Guid sessionId, [FromBody] StartTrainingDto? dto, CancellationToken ct)
            => AsAthlete(sessionId, null, null, a => training.StartAsync(a, sessionId, dto ?? new StartTrainingDto(), Zone, ct), ct);

        [HttpPut("sections/{sectionId:guid}")]
        public Task<ActionResult<ResponseContract<TrainingPlayerSectionDto>>> SetSection(
            Guid sectionId, TrainingSectionResultDto dto, CancellationToken ct)
            => AsAthlete(null, null, sectionId, a => training.SetSectionAsync(a, sectionId, dto, ct), ct);

        [HttpPost("sessions/{sessionId:guid}/finish")]
        public Task<ActionResult<ResponseContract<TrainingFinishResultDto>>> Finish(
            Guid sessionId, [FromBody] FinishTrainingDto? dto, CancellationToken ct)
            => AsAthlete(sessionId, null, null, a => training.FinishAsync(a, sessionId, dto ?? new FinishTrainingDto(), Zone, ct), ct);

        [HttpPost("sessions/{sessionId:guid}/photos")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(10 * 1024 * 1024)]
        public Task<ActionResult<ResponseContract<TrainingPlayerDto>>> UploadPhoto(Guid sessionId, IFormFile file, CancellationToken ct)
            => AsAthlete(sessionId, null, null, a => training.UploadPhotoAsync(a, sessionId, file, Zone, ct), ct);

        [HttpPut("sessions/{sessionId:guid}/order")]
        public Task<ActionResult<ResponseContract<TrainingPlayerDto>>> SetOrder(Guid sessionId, PartOrderDto dto, CancellationToken ct)
            => AsAthlete(sessionId, null, null, a => training.SetOrderAsync(a, sessionId, dto, Zone, ct), ct);

        [HttpPost("sessions/{sessionId:guid}/pause")]
        public Task<ActionResult<ResponseContract<TrainingPlayerDto>>> Pause(Guid sessionId, CancellationToken ct)
            => AsAthlete(sessionId, null, null, a => training.PauseAsync(a, sessionId, true, Zone, ct), ct);

        [HttpPost("sessions/{sessionId:guid}/resume")]
        public Task<ActionResult<ResponseContract<TrainingPlayerDto>>> Resume(Guid sessionId, CancellationToken ct)
            => AsAthlete(sessionId, null, null, a => training.PauseAsync(a, sessionId, false, Zone, ct), ct);

        [HttpDelete("sessions/{sessionId:guid}/photos/{slot:int}")]
        public Task<ActionResult<ResponseContract<TrainingPlayerDto>>> DeletePhoto(Guid sessionId, int slot, CancellationToken ct)
            => AsAthlete(sessionId, null, null, a => training.DeletePhotoAsync(a, sessionId, slot, Zone, ct), ct);

        [HttpPut("parts/{partId:guid}/rpe")]
        public Task<ActionResult<ResponseContract<TrainingPlayerDto>>> SetPartRpe(Guid partId, PartRpeDto dto, CancellationToken ct)
            => AsAthlete(null, partId, null, a => training.SetPartRpeAsync(a, partId, dto, Zone, ct), ct);

        [HttpPost("parts/{partId:guid}/photo")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(10 * 1024 * 1024)]
        public Task<ActionResult<ResponseContract<TrainingPlayerDto>>> UploadPartPhoto(Guid partId, IFormFile file, CancellationToken ct)
            => AsAthlete(null, partId, null, a => training.UploadPartPhotoAsync(a, partId, file, Zone, ct), ct);

        [HttpDelete("parts/{partId:guid}/photo")]
        public Task<ActionResult<ResponseContract<TrainingPlayerDto>>> DeletePartPhoto(Guid partId, CancellationToken ct)
            => AsAthlete(null, partId, null, a => training.DeletePartPhotoAsync(a, partId, Zone, ct), ct);
    }
}
