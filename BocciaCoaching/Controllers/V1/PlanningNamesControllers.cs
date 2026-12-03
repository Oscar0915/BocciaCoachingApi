using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Planning;
using BocciaCoaching.Services.Planning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>ES: Nombres vigentes de los microciclos base y de los mesociclos (para la app).</summary>
    [Route("api/v1/planning-names")]
    [Tags("Planificación")]
    [Authorize]
    public sealed class PlanningNamesController(IPlanningNamesService service) : ApiControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<ResponseContract<PlanningNamesDto>>> Get(CancellationToken ct)
            => FromResult(await service.GetAsync(ct));
    }
}

namespace BocciaCoaching.Controllers.V1.Admin
{
    /// <summary>
    /// ES: Back office — nombres de los microciclos base (ordinario, choque…) y de los mesociclos
    /// (acumulación, desarrollador…). Solo administradores.
    /// </summary>
    [Route("api/v1/admin/planning-names")]
    [Tags("Back office · Planificación")]
    [Authorize(Roles = AuthRoles.Admin)]
    public sealed class AdminPlanningNamesController(IPlanningNamesService service) : ApiControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<ResponseContract<PlanningNamesDto>>> Get(CancellationToken ct)
            => FromResult(await service.GetAsync(ct));

        /// <summary>Guarda nombres (vacío o igual al original = vuelve al original).</summary>
        [HttpPut]
        public async Task<ActionResult<ResponseContract<SavePlanningNamesResultDto>>> Save(SavePlanningNamesDto dto, CancellationToken ct)
            => FromResult(await service.SaveAsync(User.GetUserId(), dto, ct));

        /// <summary>Vuelve a los nombres originales (todos, de un grupo o de un tipo).</summary>
        [HttpDelete]
        public async Task<ActionResult<ResponseContract<PlanningNamesDto>>> Reset(
            [FromQuery] string? kind, [FromQuery] string? key, CancellationToken ct)
            => FromResult(await service.ResetAsync(kind, key, ct));
    }
}
