using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Statistic;
using BocciaCoaching.Models.DTO.Team;
using BocciaCoaching.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: Equipos (API REST v1).
    /// </summary>
    [Route("api/v1/teams")]
    [Tags("Teams")]
    public sealed class TeamsController(ITeamService teamService, IAccessGuard access) : ApiControllerBase
    {
        private const string GetTeamRoute = "GetTeamById";
        private const string GetMembersRoute = "GetTeamMembers";

        /// <summary>Obtiene un equipo por su identificador.</summary>
        [HttpGet("{teamId:guid}", Name = GetTeamRoute)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ResponseContract<TeamSummaryDto>>> GetById(Guid teamId, CancellationToken cancellationToken)
        {
            if (!await access.CanViewTeamAsync(User, teamId, cancellationToken)) return this.Denied<TeamSummaryDto>();
            return FromResult(await teamService.GetTeamByIdAsync(teamId, cancellationToken));
        }

        /// <summary>Crea un equipo. El entrenador queda vinculado automáticamente como miembro.</summary>
        [HttpPost]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ResponseContract<Guid>>> Create(RequestTeamDto request, CancellationToken cancellationToken)
        {
            // El equipo es de quien lo crea (un Admin puede crearlo para otro entrenador).
            if (!User.IsAdmin()) request.CoachId = User.GetUserId();
            var result = await teamService.CreateTeamAsync(request, cancellationToken);
            return CreatedFromResult(result, GetTeamRoute, new { teamId = result.Data });
        }

        /// <summary>Actualiza los datos editables de un equipo.</summary>
        [HttpPut("{teamId:guid}")]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ResponseContract<bool>>> Update(Guid teamId, RequestUpdateTeamDto request, CancellationToken cancellationToken)
        {
            if (!await access.CanManageTeamAsync(User, teamId, cancellationToken)) return this.Denied<bool>();
            request.TeamId = teamId; // la ruta es la fuente de verdad del identificador
            return FromResult(await teamService.UpdateTeamAsync(request, cancellationToken));
        }

        /// <summary>Lista los integrantes de un equipo. Filtra por rol si se envía <c>roleId</c>.</summary>
        [HttpGet("{teamId:guid}/members", Name = GetMembersRoute)]
        public async Task<ActionResult<ResponseContract<List<TeamMemberDto>>>> GetMembers(
            Guid teamId, [FromQuery] Guid? roleId, CancellationToken cancellationToken)
        {
            if (!await access.CanViewTeamAsync(User, teamId, cancellationToken)) return this.Denied<List<TeamMemberDto>>();
            return FromResult(await teamService.GetTeamMembersAsync(teamId, roleId, cancellationToken));
        }

        /// <summary>Agrega un usuario al equipo.</summary>
        [HttpPost("{teamId:guid}/members")]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<ResponseContract<bool>>> AddMember(
            Guid teamId, AddTeamMemberRequestDto request, CancellationToken cancellationToken)
        {
            // Solo el entrenador del equipo (o un co-entrenador o Admin) agrega integrantes.
            if (!await access.CanManageTeamAsync(User, teamId, cancellationToken)) return this.Denied<bool>();
            var result = await teamService.AddTeamMemberAsync(teamId, request.UserId, cancellationToken);
            return CreatedFromResult(result, GetMembersRoute, new { teamId });
        }

        /// <summary>Últimas estadísticas de fuerza del equipo registradas por un entrenador.</summary>
        [HttpGet("{teamId:guid}/strength-statistics/recent")]
        public async Task<ActionResult<ResponseContract<List<StrengthTestSummaryDto>>>> GetRecentStatistics(
            Guid teamId, [FromQuery] Guid coachId, CancellationToken cancellationToken)
        {
            if (!await access.CanManageTeamAsync(User, teamId, cancellationToken)) return this.Denied<List<StrengthTestSummaryDto>>();
            return FromResult(await teamService.GetRecentStatisticsAsync(coachId, teamId));
        }

        /// <summary>Equipos en los que el usuario es entrenador o miembro activo.</summary>
        [HttpGet("~/api/v1/users/{userId:guid}/teams")]
        public async Task<ActionResult<ResponseContract<List<TeamSummaryDto>>>> GetTeamsForUser(Guid userId, CancellationToken cancellationToken)
        {
            // Los propios equipos, o los de un atleta que el entrenador tiene a cargo.
            if (!await access.CanViewAthleteAsync(User, userId, cancellationToken)) return this.Denied<List<TeamSummaryDto>>();
            return FromResult(await teamService.GetTeamsForUserAsync(userId, cancellationToken));
        }
    }
}
