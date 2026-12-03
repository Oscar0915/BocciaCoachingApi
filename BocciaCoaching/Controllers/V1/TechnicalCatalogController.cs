using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Planning;
using BocciaCoaching.Services.Planning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>ES: Nombres vigentes de los componentes técnicos y sus ejercicios (lectura para la app).</summary>
    [Route("api/v1/technical-catalog")]
    [Tags("Planificación")]
    [Authorize]
    public sealed class TechnicalCatalogController(ITechnicalCatalogService service) : ApiControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<ResponseContract<List<TechnicalComponentDto>>>> Get(CancellationToken ct)
            => FromResult(await service.GetCatalogAsync(ct));
    }
}
