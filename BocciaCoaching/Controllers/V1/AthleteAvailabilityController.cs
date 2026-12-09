using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Training;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: Días y franjas en que el atleta autenticado puede entrenar (guía para su entrenador).
    /// </summary>
    [Route("api/v1/me/availability")]
    [Tags("Disponibilidad del atleta")]
    [Authorize]
    public sealed class MyAvailabilityController(IAthleteAvailabilityService service) : ApiControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<ResponseContract<AthleteAvailabilityDto>>> Get(CancellationToken ct)
            => FromResult(await service.GetAsync(User.GetUserId(), ct));

        /// <summary>Guarda los 7 días: disponible, franjas (mañana/tarde/noche) y máximo de sesiones por día.</summary>
        [HttpPut]
        public async Task<ActionResult<ResponseContract<AthleteAvailabilityDto>>> Save(SaveAvailabilityDto dto, CancellationToken ct)
            => FromResult(await service.SaveAsync(User.GetUserId(), dto, ct));
    }

    /// <summary>ES: Disponibilidad de los atletas, vista por su entrenador (solo lectura).</summary>
    [Route("api/v1/coach")]
    [Tags("Disponibilidad del atleta")]
    [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin)]
    public sealed class CoachAvailabilityController(IAthleteAvailabilityService service) : ApiControllerBase
    {
        [HttpGet("athletes/{athleteId:guid}/availability")]
        public async Task<ActionResult<ResponseContract<AthleteAvailabilityDto>>> ForAthlete(Guid athleteId, CancellationToken ct)
            => FromResult(await service.GetForCoachAsync(User.GetUserId(), athleteId, ct));

        /// <summary>
        /// Disponibilidad del atleta de una semana y las sesiones que ya tiene, para advertir al
        /// programar en un día no disponible o que ya está lleno. [excludeSessionId] = la sesión que se edita.
        /// </summary>
        [HttpGet("microcycles/{microcycleId:guid}/availability")]
        public async Task<ActionResult<ResponseContract<MicrocycleAvailabilityDto>>> ForMicrocycle(
            Guid microcycleId, [FromQuery] Guid? excludeSessionId, CancellationToken ct)
            => FromResult(await service.ForMicrocycleAsync(User.GetUserId(), microcycleId, excludeSessionId, ct));
    }
}
