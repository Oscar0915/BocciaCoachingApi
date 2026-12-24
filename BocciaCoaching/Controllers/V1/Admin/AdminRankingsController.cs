using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Rankings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1.Admin
{
    /// <summary>ES: Back office — rankings mundial y por países: carga, vínculos con cuentas y publicación.</summary>
    [Route("api/v1/admin/rankings")]
    [Tags("Back office · Ranking")]
    [Authorize(Roles = AuthRoles.Admin)]
    public sealed class AdminRankingsController(IAdminRankingService service, IWorldBocciaImportService worldBoccia) : ApiControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<ResponseContract<List<RankingPublicationDto>>>> List([FromQuery] RankingListQuery query, CancellationToken ct)
            => FromResult(await service.ListAsync(query, ct));

        /// <summary>Qué país tiene lista propia, cuál se toma del mundial y cuál no tiene datos.</summary>
        [HttpGet("countries")]
        public async Task<ActionResult<ResponseContract<List<RankingCountryDto>>>> Countries(CancellationToken ct)
            => FromResult(await service.CountriesAsync(ct));

        /// <summary>Atletas que avisaron que están en una lista y faltan por confirmar.</summary>
        [HttpGet("claims")]
        public async Task<ActionResult<ResponseContract<List<RankingClaimDto>>>> Claims(CancellationToken ct)
            => FromResult(await service.ClaimsAsync(ct));

        [HttpPut("claims/{claimId:guid}")]
        public async Task<ActionResult<ResponseContract<bool>>> ResolveClaim(Guid claimId, ResolveRankingClaimDto dto, CancellationToken ct)
            => FromResult(await service.ResolveClaimAsync(claimId, dto, ct));

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<ResponseContract<AdminRankingDetailDto>>> Get(Guid id, CancellationToken ct)
            => FromResult(await service.GetAsync(id, ct));

        /// <summary>Trae el ranking mundial vigente de World Boccia: las 11 listas quedan en borrador.</summary>
        [HttpPost("world-boccia")]
        public async Task<ActionResult<ResponseContract<RankingImportDto>>> ImportWorld(CancellationToken ct)
            => FromResult(await worldBoccia.ImportAsync(User.GetUserId(), ct));

        /// <summary>Publica juntos los borradores del mundial de una fecha.</summary>
        [HttpPost("world-boccia/publish")]
        public async Task<ActionResult<ResponseContract<int>>> PublishWorld(PublishWorldRankingDto dto, CancellationToken ct)
            => FromResult(await worldBoccia.PublishAsync(User.GetUserId(), dto, ct));

        /// <summary>Crea un borrador con sus filas.</summary>
        [HttpPost]
        public async Task<ActionResult<ResponseContract<AdminRankingDetailDto>>> Create(SaveRankingDto dto, CancellationToken ct)
            => FromResult(await service.SaveAsync(User.GetUserId(), null, dto, ct));

        [HttpPut("{id:guid}")]
        public async Task<ActionResult<ResponseContract<AdminRankingDetailDto>>> Update(Guid id, SaveRankingDto dto, CancellationToken ct)
            => FromResult(await service.SaveAsync(User.GetUserId(), id, dto, ct));

        [HttpDelete("{id:guid}")]
        public async Task<ActionResult<ResponseContract<bool>>> Delete(Guid id, CancellationToken ct)
            => FromResult(await service.DeleteAsync(id, ct));

        /// <summary>Lo hace visible en la app y, si se pide, avisa a los atletas vinculados.</summary>
        [HttpPost("{id:guid}/publish")]
        public async Task<ActionResult<ResponseContract<AdminRankingDetailDto>>> Publish(Guid id, PublishRankingDto dto, CancellationToken ct)
            => FromResult(await service.PublishAsync(User.GetUserId(), id, dto, ct));

        /// <summary>Lo quita de la app y lo devuelve a borrador.</summary>
        [HttpPost("{id:guid}/unpublish")]
        public async Task<ActionResult<ResponseContract<AdminRankingDetailDto>>> Unpublish(Guid id, CancellationToken ct)
            => FromResult(await service.UnpublishAsync(id, ct));

        [HttpPost("{id:guid}/entries")]
        public async Task<ActionResult<ResponseContract<AdminRankingDetailDto>>> AddEntry(Guid id, SaveRankingRowDto dto, CancellationToken ct)
            => FromResult(await service.SaveEntryAsync(id, null, dto, ct));

        [HttpPut("{id:guid}/entries/{entryId:guid}")]
        public async Task<ActionResult<ResponseContract<AdminRankingDetailDto>>> UpdateEntry(Guid id, Guid entryId, SaveRankingRowDto dto, CancellationToken ct)
            => FromResult(await service.SaveEntryAsync(id, entryId, dto, ct));

        [HttpDelete("{id:guid}/entries/{entryId:guid}")]
        public async Task<ActionResult<ResponseContract<AdminRankingDetailDto>>> RemoveEntry(Guid id, Guid entryId, CancellationToken ct)
            => FromResult(await service.RemoveEntryAsync(id, entryId, ct));

        /// <summary>Vincula la fila con la cuenta de un atleta; sin cuenta, quita el vínculo y la sugerencia.</summary>
        [HttpPut("{id:guid}/entries/{entryId:guid}/link")]
        public async Task<ActionResult<ResponseContract<AdminRankingDetailDto>>> Link(Guid id, Guid entryId, LinkRankingEntryDto dto, CancellationToken ct)
            => FromResult(await service.LinkAsync(id, entryId, dto, ct));
    }
}
