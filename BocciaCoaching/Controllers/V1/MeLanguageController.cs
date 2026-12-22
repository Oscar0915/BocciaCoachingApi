using BocciaCoaching.Data;
using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.I18n;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Controllers.V1
{
    public sealed class SaveLanguageDto
    {
        /// <summary>ES: es | en | pt</summary>
        public string Language { get; set; } = "es";
    }

    /// <summary>
    /// ES: Idioma del usuario (es | en | pt). La app lo manda al cambiarlo en Ajustes;
    /// los textos que genera el servidor (recordatorios, convocatorias, resultados) salen en él.
    /// </summary>
    [ApiController]
    [Route("api/v1/me/language")]
    [Authorize]
    [Produces("application/json")]
    public sealed class MeLanguageController(ApplicationDbContext context) : ApiControllerBase
    {
        [HttpPut]
        public async Task<ActionResult<ResponseContract<string>>> Save(SaveLanguageDto dto, CancellationToken ct)
        {
            var lang = ServerTexts.Normalize(dto.Language);
            var userId = User.GetUserId();
            await context.Users.Where(u => u.UserId == userId && u.Language != lang)
                .ExecuteUpdateAsync(x => x.SetProperty(u => u.Language, lang), ct);
            return FromResult(ResponseContract<string>.Ok(lang, "Idioma guardado"));
        }
    }
}
