using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Planning;
using BocciaCoaching.Services.Planning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1.Admin
{
    /// <summary>
    /// ES: Back office — catálogo técnico: nombres de los componentes (Propulsión, SAREMAS+, 2x1,
    /// Escenarios de juego) y de sus ejercicios. Solo administradores.
    /// </summary>
    [Route("api/v1/admin/technical-catalog")]
    [Tags("Back office · Catálogo técnico")]
    [Authorize(Roles = AuthRoles.Admin)]
    public sealed class AdminTechnicalCatalogController(ITechnicalCatalogService service) : ApiControllerBase
    {
        /// <summary>Componentes y ejercicios con su nombre vigente y el original.</summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<List<TechnicalComponentDto>>>> Get(CancellationToken ct)
            => FromResult(await service.GetCatalogAsync(ct));

        /// <summary>
        /// Guarda nombres. Un nombre vacío (o igual al original) vuelve al original.
        /// Con <c>applyToScheduledSessions</c> también renombra las sesiones aún no iniciadas.
        /// </summary>
        [HttpPut]
        public async Task<ActionResult<ResponseContract<SaveTechnicalCatalogResultDto>>> Save(SaveTechnicalCatalogDto dto, CancellationToken ct)
            => FromResult(await service.SaveAsync(User.GetUserId(), dto, ct));

        /// <summary>Vuelve todos los nombres a los originales.</summary>
        [HttpDelete]
        public async Task<ActionResult<ResponseContract<List<TechnicalComponentDto>>>> Reset(CancellationToken ct)
            => FromResult(await service.ResetAsync(ct));
    }
}
