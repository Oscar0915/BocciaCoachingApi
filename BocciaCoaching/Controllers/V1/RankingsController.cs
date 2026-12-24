using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Features;
using BocciaCoaching.Services.Rankings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>ES: Ranking mundial y del país del usuario, y dónde está ubicado.</summary>
    [ApiController]
    [Route("api/v1/rankings")]
    [Authorize(Roles = AuthRoles.Athlete + "," + AuthRoles.Coach + "," + AuthRoles.Admin)]
    [Produces("application/json")]
    public sealed class RankingsController(IRankingService service, IFeatureAccessService features) : ApiControllerBase
    {
        /// <summary>Mi puesto mundial y nacional según mi país, categoría y rama.</summary>
        [HttpGet("me")]
        public async Task<ActionResult<ResponseContract<MyRankingDto>>> Mine(CancellationToken ct)
            => await LockedAsync<MyRankingDto>(ct) ?? FromResult(await service.MineAsync(User.GetUserId(), ct));

        /// <summary>La lista vigente. scope: world | country (el país sale del perfil).</summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<RankingBoardDto>>> Board([FromQuery] string? scope, [FromQuery(Name = "event")] string? eventKey, [FromQuery] string? branch, CancellationToken ct)
            => await LockedAsync<RankingBoardDto>(ct)
               ?? FromResult(await service.BoardAsync(User.GetUserId(), User.IsInRole(AuthRoles.Athlete), scope, eventKey, branch, ct));

        /// <summary>Puestos de los atletas de mis equipos.</summary>
        [HttpGet("my-athletes")]
        [Authorize(Roles = AuthRoles.Coach)]
        public async Task<ActionResult<ResponseContract<List<AthleteRankingDto>>>> MyAthletes([FromQuery] string? scope, CancellationToken ct)
            => await LockedAsync<List<AthleteRankingDto>>(ct) ?? FromResult(await service.MyAthletesAsync(User.GetUserId(), scope, ct));

        /// <summary>"Estoy en la lista": avisa qué fila es la suya para que el back office la confirme.</summary>
        [HttpPost("entries/{entryId:guid}/claim")]
        [Authorize(Roles = AuthRoles.Athlete)]
        public async Task<ActionResult<ResponseContract<bool>>> Claim(Guid entryId, CancellationToken ct)
            => await LockedAsync<bool>(ct) ?? FromResult(await service.ClaimAsync(User.GetUserId(), entryId, ct));

        /// <summary>ES: El ranking es de los dos roles: basta con que el plan lo incluya para uno de los suyos.</summary>
        private async Task<ActionResult<ResponseContract<T>>?> LockedAsync<T>(CancellationToken ct)
        {
            if (User.IsAdmin()) return null;
            var keys = new List<string>();
            if (User.IsInRole(AuthRoles.Athlete)) keys.Add("athlete.ranking");
            if (User.IsInRole(AuthRoles.Coach)) keys.Add("coach.ranking");
            foreach (var key in keys)
                if (await features.IsEnabledAsync(User.GetUserId(), key, ct)) return null;
            Response.Headers[RequireFeatureAttribute.LockedHeader] = keys.FirstOrDefault() ?? "athlete.ranking";
            return FromResult(ResponseContract<T>.Forbidden("\"Ranking\" no está incluida en tu plan. Cambia de plan para usarla."));
        }
    }
}
