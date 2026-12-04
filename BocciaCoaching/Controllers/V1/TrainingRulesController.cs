using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Session;
using BocciaCoaching.Services.Training;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: Reglas de las sesiones de entrenamiento del equipo: ubicación (escenario), fotos de
    /// evidencia y control de ritmo según el VPM del atleta.
    /// </summary>
    [Route("api/v1/teams/{teamId:guid}/training-settings")]
    [Tags("Entrenamiento")]
    [Authorize]
    public sealed class TeamTrainingSettingsController(ITrainingRulesService service) : ApiControllerBase
    {
        private bool IsAdmin => User.IsInRole(AuthRoles.Admin);

        /// <summary>Reglas del equipo (valores por defecto si el entrenador aún no las ha definido).</summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<TeamTrainingSettingsDto>>> Get(Guid teamId, CancellationToken ct)
            => FromResult(await service.GetAsync(User.GetUserId(), IsAdmin, teamId, ct));

        /// <summary>Guarda las reglas del equipo (solo el entrenador del equipo).</summary>
        [HttpPut]
        [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin)]
        public async Task<ActionResult<ResponseContract<TeamTrainingSettingsDto>>> Save(
            Guid teamId, TeamTrainingSettingsDto dto, CancellationToken ct)
            => FromResult(await service.SaveAsync(User.GetUserId(), IsAdmin, teamId, dto, ct));
    }

    /// <summary>
    /// ES: Bloques (componentes) de una sesión de entrenamiento: además de Propulsión, SAREMAS+,
    /// 2x1 y Escenarios, el entrenador puede crear, renombrar, reordenar y borrar bloques propios.
    /// </summary>
    [Route("api/v1")]
    [Tags("Entrenamiento")]
    [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin)]
    public sealed class SessionBlocksController(ITrainingRulesService service) : ApiControllerBase
    {
        private bool IsAdmin => User.IsInRole(AuthRoles.Admin);

        /// <summary>Crea un bloque vacío al final de la sesión.</summary>
        [HttpPost("training-sessions/{sessionId:guid}/blocks")]
        public async Task<ActionResult<ResponseContract<bool>>> Add(Guid sessionId, SaveSessionBlockDto dto, CancellationToken ct)
            => FromResult(await service.AddBlockAsync(User.GetUserId(), IsAdmin, sessionId, dto, ct));

        /// <summary>Renombra o cambia el orden de un bloque.</summary>
        [HttpPut("session-blocks/{partId:guid}")]
        public async Task<ActionResult<ResponseContract<bool>>> Update(Guid partId, SaveSessionBlockDto dto, CancellationToken ct)
            => FromResult(await service.UpdateBlockAsync(User.GetUserId(), IsAdmin, partId, dto, ct));

        /// <summary>Borra un bloque y sus tandas (no si la sesión ya empezó).</summary>
        [HttpDelete("session-blocks/{partId:guid}")]
        public async Task<ActionResult<ResponseContract<bool>>> Delete(Guid partId, CancellationToken ct)
            => FromResult(await service.DeleteBlockAsync(User.GetUserId(), IsAdmin, partId, ct));
    }
}
