using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Macrocycle;
using BocciaCoaching.Services.Planning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: Macrociclo general del equipo: calendario de la temporada con todos los eventos y los
    /// atletas que van a cada uno. "Generar" crea o sincroniza los macrociclos individuales.
    /// </summary>
    [Route("api/v1/team-macrocycles")]
    [Tags("Planificación")]
    [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin)]
    public sealed class TeamMacrocycleController(ITeamMacrocycleService service) : ApiControllerBase
    {
        private bool IsAdmin => User.IsInRole(AuthRoles.Admin);

        /// <summary>Macrociclos generales de un equipo.</summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<List<TeamMacrocycleSummaryDto>>>> List([FromQuery] Guid teamId, CancellationToken ct)
            => FromResult(await service.ListAsync(User.GetUserId(), IsAdmin, teamId, ct));

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<ResponseContract<TeamMacrocycleDto>>> Get(Guid id, CancellationToken ct)
            => FromResult(await service.GetAsync(User.GetUserId(), IsAdmin, id, ct));

        [HttpPost]
        public async Task<ActionResult<ResponseContract<TeamMacrocycleDto>>> Create(SaveTeamMacrocycleDto dto, CancellationToken ct)
            => FromResult(await service.CreateAsync(User.GetUserId(), IsAdmin, dto, ct));

        /// <summary>Reemplaza el macrociclo general completo (datos, atletas y eventos).</summary>
        [HttpPut("{id:guid}")]
        public async Task<ActionResult<ResponseContract<TeamMacrocycleDto>>> Update(Guid id, SaveTeamMacrocycleDto dto, CancellationToken ct)
            => FromResult(await service.UpdateAsync(User.GetUserId(), IsAdmin, id, dto, ct));

        /// <summary>Borra el macrociclo general (los individuales se conservan).</summary>
        [HttpDelete("{id:guid}")]
        public async Task<ActionResult<ResponseContract<bool>>> Delete(Guid id, CancellationToken ct)
            => FromResult(await service.DeleteAsync(User.GetUserId(), IsAdmin, id, ct));

        /// <summary>Crea o sincroniza el macrociclo individual de cada atleta con sus eventos.</summary>
        [HttpPost("{id:guid}/generate")]
        public async Task<ActionResult<ResponseContract<TeamMacrocycleGenerateResultDto>>> Generate(Guid id, CancellationToken ct)
            => FromResult(await service.GenerateAsync(User.GetUserId(), IsAdmin, id, ct));
    }
}
