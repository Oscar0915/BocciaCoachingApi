using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.Features;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Features;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: Funcionalidades por rol y por plan de suscripción (ver docs/FEATURES.md).
    /// </summary>
    [Route("api/v1/features")]
    [Tags("Funcionalidades por plan")]
    public sealed class FeaturesController(IFeatureAccessService service) : ApiControllerBase
    {
        /// <summary>Catálogo de funcionalidades por rol (lo usa el back office para configurar los planes).</summary>
        [HttpGet("catalog")]
        public ActionResult<ResponseContract<List<FeatureDto>>> Catalog()
            => FromResult(service.GetCatalog());

        /// <summary>
        /// Funcionalidades del usuario autenticado para sus roles, con <c>enabled</c> según su plan y,
        /// para las bloqueadas, los planes que las incluyen (<c>availableIn</c>).
        /// </summary>
        [HttpGet("me")]
        public async Task<ActionResult<ResponseContract<MyFeaturesDto>>> Me(CancellationToken ct)
        {
            var roles = User.FindAll("role").Select(c => c.Value);
            return FromResult(await service.GetForUserAsync(User.GetUserId(), roles, ct));
        }
    }
}
