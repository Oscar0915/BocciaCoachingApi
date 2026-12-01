using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.Admin;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.BackOffice;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1.Admin
{
    /// <summary>ES: Back office — indicadores. Roles Admin y Support.</summary>
    [Route("api/v1/admin/dashboard")]
    [Tags("Back office · Dashboard")]
    [Authorize(Roles = AuthRoles.BackOffice)]
    public sealed class AdminDashboardController(IBackOfficeDashboardService service) : ApiControllerBase
    {
        /// <summary>Totales de usuarios, PQRS (abiertas, vencidas, por vencer) y tickets (abiertos, SLA vencido, sin asignar).</summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<BackOfficeDashboardDto>>> Get(CancellationToken ct)
            => FromResult(await service.GetAsync(ct));
    }
}
