using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.AssessSaremas;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.SaremasDesign;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: Pruebas SAREMAS+ diseñadas por el entrenador (componentes, orden, diagonal y
    /// descripción de los niveles). La prueba estándar de 28 lanzamientos siempre aparece primero.
    /// </summary>
    [Route("api/v1/saremas/templates")]
    [Tags("SAREMAS+ — Pruebas")]
    [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin)]
    public sealed class SaremasTemplatesController(ISaremasTemplateService service) : ApiControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<ResponseContract<List<SaremasTemplateDto>>>> List(CancellationToken ct)
            => FromResult(await service.ListAsync(User.GetUserId(), ct));

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<ResponseContract<SaremasTemplateDto>>> Get(Guid id, CancellationToken ct)
            => FromResult(await service.GetAsync(User.GetUserId(), id, ct));

        [HttpPost]
        public async Task<ActionResult<ResponseContract<SaremasTemplateDto>>> Create(SaremasTemplateDto dto, CancellationToken ct)
            => FromResult(await service.SaveAsync(User.GetUserId(), null, dto, ct));

        [HttpPut("{id:guid}")]
        public async Task<ActionResult<ResponseContract<SaremasTemplateDto>>> Update(Guid id, SaremasTemplateDto dto, CancellationToken ct)
            => FromResult(await service.SaveAsync(User.GetUserId(), id, dto, ct));

        [HttpDelete("{id:guid}")]
        public async Task<ActionResult<ResponseContract<bool>>> Delete(Guid id, CancellationToken ct)
            => FromResult(await service.DeleteAsync(User.GetUserId(), id, ct));
    }
}
