using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.Achievements;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Achievements;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>ES: Logros del atleta autenticado (medallas, torneos y entrenador a cargo).</summary>
    [Route("api/v1/me/achievements")]
    [Tags("Logros del atleta")]
    [Authorize(Roles = AuthRoles.Athlete)]
    [RequireFeature("athlete.achievements")]
    public sealed class MyAchievementsController(IAchievementService service) : ApiControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<ResponseContract<AchievementsDto>>> List(CancellationToken ct)
            => FromResult(await service.ListAsync(User.GetUserId(), User.GetUserId(), false, ct));

        /// <summary>Entrenadores de mis equipos, para asociarlos a un logro.</summary>
        [HttpGet("coaches")]
        public async Task<ActionResult<ResponseContract<List<AchievementCoachDto>>>> Coaches(CancellationToken ct)
            => FromResult(await service.CoachesAsync(User.GetUserId(), ct));

        /// <summary>Equipos actuales y los usados en logros anteriores, para asociarlos a un logro.</summary>
        [HttpGet("teams")]
        public async Task<ActionResult<ResponseContract<List<AchievementTeamDto>>>> Teams(CancellationToken ct)
            => FromResult(await service.TeamsAsync(User.GetUserId(), ct));

        [HttpPost]
        public async Task<ActionResult<ResponseContract<AchievementDto>>> Create(AchievementDto dto, CancellationToken ct)
            => FromResult(await service.SaveAsync(User.GetUserId(), null, dto, ct));

        [HttpPut("{id:guid}")]
        public async Task<ActionResult<ResponseContract<AchievementDto>>> Update(Guid id, AchievementDto dto, CancellationToken ct)
            => FromResult(await service.SaveAsync(User.GetUserId(), id, dto, ct));

        [HttpDelete("{id:guid}")]
        public async Task<ActionResult<ResponseContract<bool>>> Delete(Guid id, CancellationToken ct)
            => FromResult(await service.DeleteAsync(User.GetUserId(), id, ct));
    }

    /// <summary>ES: Medallero resumido de varios atletas (miniaturas de perfil).</summary>
    [Route("api/v1/achievements")]
    [Tags("Logros del atleta")]
    [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin + "," + AuthRoles.Athlete)]
    public sealed class AchievementMedalsController(IAchievementService service) : ApiControllerBase
    {
        /// <summary>`GET medals?athleteIds=id1,id2`: oros, platas, bronces y torneos por atleta.</summary>
        [HttpGet("medals")]
        public async Task<ActionResult<ResponseContract<List<MedalTallyDto>>>> Medals(
            [FromQuery] string? athleteIds, CancellationToken ct)
        {
            var ids = (athleteIds ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(s => Guid.TryParse(s, out var g) ? g : Guid.Empty)
                .Where(g => g != Guid.Empty)
                .ToList();
            return FromResult(await service.MedalsAsync(User.GetUserId(), ids, User.IsInRole(AuthRoles.Admin), ct));
        }
    }

    /// <summary>ES: Logros de un atleta, para sus entrenadores (solo lectura).</summary>
    [Route("api/v1/athletes/{athleteId:guid}/achievements")]
    [Tags("Logros del atleta")]
    [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin + "," + AuthRoles.Athlete)]
    public sealed class AthleteAchievementsController(IAchievementService service) : ApiControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<ResponseContract<AchievementsDto>>> List(Guid athleteId, CancellationToken ct)
            => FromResult(await service.ListAsync(User.GetUserId(), athleteId, User.IsInRole(AuthRoles.Admin), ct));
    }
}
