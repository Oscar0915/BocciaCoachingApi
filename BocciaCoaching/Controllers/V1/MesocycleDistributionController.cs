using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Macrocycle;
using BocciaCoaching.Services.Planning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>ES: Porcentajes de entrenamiento por tipo de mesociclo del entrenador autenticado.</summary>
    [Route("api/v1/me/mesocycle-distributions")]
    [Tags("Planificación · Distribución por mesociclo")]
    [Authorize]
    public sealed class MesocycleDistributionController(IMesocycleDistributionService service) : ApiControllerBase
    {
        /// <summary>Los 6 tipos de mesociclo con su distribución (definida o sugerida).</summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<List<MesocycleDistributionDto>>>> Get(CancellationToken ct)
            => FromResult(await service.GetAsync(User.GetUserId(), ct));

        /// <summary>Guarda una o varias distribuciones (cada una debe sumar 100%) y opcionalmente las aplica a macrociclos.</summary>
        [HttpPut]
        public async Task<ActionResult<ResponseContract<List<MesocycleDistributionDto>>>> Save(SaveMesocycleDistributionsDto dto, CancellationToken ct)
            => FromResult(await service.SaveAsync(User.GetUserId(), dto, ct));

        /// <summary>Vuelve a los valores sugeridos de un tipo ("all" = todos).</summary>
        [HttpDelete("{mesocycleType}")]
        public async Task<ActionResult<ResponseContract<List<MesocycleDistributionDto>>>> Reset(string mesocycleType, CancellationToken ct)
            => FromResult(await service.ResetAsync(User.GetUserId(), mesocycleType, ct));

        /// <summary>Aplica la distribución por tipo de mesociclo a todas las semanas de un macrociclo.</summary>
        [HttpPost("apply/{macrocycleId:guid}")]
        public async Task<ActionResult<ResponseContract<ApplyMesocycleDistributionResultDto>>> Apply(Guid macrocycleId, CancellationToken ct)
            => FromResult(await service.ApplyToMacrocycleAsync(User.GetUserId(), macrocycleId, ct));
    }
}
