using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: Informe PDF del atleta. Lo descargan el propio atleta, sus entrenadores actuales y su
    /// entidad; sigue la plantilla pedida o la estándar definida en el back office.
    /// </summary>
    [Route("api/v1/athletes/{athleteId:guid}")]
    [Tags("Informes")]
    [Authorize]
    public sealed class AthleteReportController(
        IAccessGuard access,
        IReportTemplateService templates,
        IAthleteReportDataService data) : ApiControllerBase
    {
        /// <summary>`from`/`to` opcionales (por defecto, los últimos 90 días); `templateId` opcional.</summary>
        [HttpGet("report.pdf")]
        public async Task<IActionResult> Report(Guid athleteId, [FromQuery] Guid? templateId,
            [FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
        {
            var me = User.GetUserId();
            if (me != athleteId && !await access.CanReadAthleteAsync(User, athleteId, ct))
                return this.Denied<bool>("Solo el atleta, sus entrenadores actuales y su entidad descargan su informe.");

            var end = (to ?? DateTime.UtcNow).Date;
            var start = (from ?? end.AddDays(-90)).Date;
            if (start > end) (start, end) = (end, start);
            if ((end - start).TotalDays > 400) start = end.AddDays(-400);

            var report = await data.LoadAsync(athleteId, start, end, ct);
            if (report == null) return NotFound(ResponseContract<bool>.NotFound("El atleta no existe."));
            var template = await templates.EffectiveAsync(templateId, ct);
            var pdf = AthleteReportPdf.Generate(template, report);
            var name = $"informe-{Slug(report.AthleteName)}-{end:yyyyMMdd}.pdf";
            return File(pdf, "application/pdf", name);
        }

        private static string Slug(string name)
        {
            var clean = new string(name.ToLowerInvariant()
                .Replace('á', 'a').Replace('é', 'e').Replace('í', 'i').Replace('ó', 'o').Replace('ú', 'u').Replace('ñ', 'n')
                .Select(ch => char.IsLetterOrDigit(ch) ? ch : '-').ToArray());
            while (clean.Contains("--")) clean = clean.Replace("--", "-");
            return clean.Trim('-');
        }
    }
}

namespace BocciaCoaching.Controllers.V1.Admin
{
    /// <summary>ES: Back office — plantillas del informe PDF del atleta (se arman arrastrando componentes).</summary>
    [Route("api/v1/admin/report-templates")]
    [Tags("Back office · Informes")]
    [Authorize(Roles = AuthRoles.Admin)]
    public sealed class AdminReportTemplatesController(IReportTemplateService service) : ApiControllerBase
    {
        /// <summary>Los componentes que se pueden arrastrar a la hoja.</summary>
        [HttpGet("catalog")]
        public ActionResult<ResponseContract<ReportCatalogItemDto[]>> Catalog()
            => FromResult(ResponseContract<ReportCatalogItemDto[]>.Ok(ReportCatalog.Items));

        [HttpGet]
        public async Task<ActionResult<ResponseContract<List<ReportTemplateDto>>>> List(CancellationToken ct)
            => FromResult(await service.ListAsync(ct));

        [HttpPost]
        public async Task<ActionResult<ResponseContract<ReportTemplateDto>>> Create(ReportTemplateDto dto, CancellationToken ct)
            => FromResult(await service.SaveAsync(User.GetUserId(), null, dto, ct));

        [HttpPut("{id:guid}")]
        public async Task<ActionResult<ResponseContract<ReportTemplateDto>>> Update(Guid id, ReportTemplateDto dto, CancellationToken ct)
            => FromResult(await service.SaveAsync(User.GetUserId(), id, dto, ct));

        [HttpDelete("{id:guid}")]
        public async Task<ActionResult<ResponseContract<bool>>> Delete(Guid id, CancellationToken ct)
            => FromResult(await service.DeleteAsync(id, ct));

        /// <summary>Vista previa de la plantilla con un atleta de ejemplo (datos inventados).</summary>
        [HttpPost("preview.pdf")]
        public IActionResult Preview(ReportTemplateDto dto)
        {
            if (dto.Components.Count == 0) dto = ReportCatalog.BuiltIn();
            var pdf = AthleteReportPdf.Generate(dto, AthleteReportDataService.Sample());
            return File(pdf, "application/pdf", "vista-previa.pdf");
        }
    }
}
