using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Planning;
using BocciaCoaching.Services.Planning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: Efectividad actual del atleta en cada ejercicio técnico (según sus últimas evaluaciones),
    /// para tenerla a la vista mientras se programa el microciclo o una sesión.
    /// </summary>
    [Route("api/v1")]
    [Tags("Planificación")]
    [Authorize]
    public sealed class EffectivenessController(IEffectivenessService service) : ApiControllerBase
    {
        private bool IsAdmin => User.IsInRole(AuthRoles.Admin);

        /// <summary>Efectividad del atleta por componente y ejercicio.</summary>
        [HttpGet("athletes/{athleteId:guid}/effectiveness")]
        public async Task<ActionResult<ResponseContract<AthleteEffectivenessDto>>> ForAthlete(Guid athleteId, CancellationToken ct)
            => FromResult(await service.ForAthleteAsync(User.GetUserId(), IsAdmin, athleteId, ct));

        /// <summary>Rendimiento por distancia (cada 0,5 m) y las 3 distancias más débiles.</summary>
        [HttpGet("athletes/{athleteId:guid}/distance-profile")]
        public async Task<ActionResult<ResponseContract<DistanceProfileDto>>> DistanceProfile(Guid athleteId, CancellationToken ct)
            => FromResult(await service.DistanceProfileAsync(User.GetUserId(), IsAdmin, athleteId, ct));

        /// <summary>Efectividad del atleta dueño de la sesión a la que pertenece la parte.</summary>
        [HttpGet("session-parts/{sessionPartId:guid}/effectiveness")]
        public async Task<ActionResult<ResponseContract<AthleteEffectivenessDto>>> ForSessionPart(Guid sessionPartId, CancellationToken ct)
            => FromResult(await service.ForSessionPartAsync(User.GetUserId(), IsAdmin, sessionPartId, ct));
    }
}
