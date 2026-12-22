using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Audit;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.Configuration;
using BocciaCoaching.Models.DTO.AssessSaremas;
using BocciaCoaching.Models.DTO.Email;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Theory;
using BocciaCoaching.Services.BackOffice;
using BocciaCoaching.Services.Interfaces;
using BocciaCoaching.Services.SaremasDesign;
using BocciaCoaching.Services.Theory;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace BocciaCoaching.Controllers.V1.Admin
{
    /// <summary>ES: Back office — equipos de toda la aplicación (buscar, integrantes, correcciones).</summary>
    [Route("api/v1/admin/teams")]
    [Tags("Back office · Equipos")]
    [Authorize(Roles = AuthRoles.Admin)]
    public sealed class AdminTeamsController(IAdminTeamService service) : ApiControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<ResponseContract<PagedResult<AdminTeamSummaryDto>>>> Search([FromQuery] AdminTeamQuery query, CancellationToken ct)
            => FromResult(await service.SearchAsync(query, ct));

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<ResponseContract<AdminTeamDetailDto>>> Get(Guid id, CancellationToken ct)
            => FromResult(await service.GetAsync(id, ct));

        /// <summary>Renombra el equipo o quita su imagen (nombres o fotos inapropiados).</summary>
        [HttpPut("{id:guid}")]
        public async Task<ActionResult<ResponseContract<AdminTeamDetailDto>>> Update(Guid id, AdminSaveTeamDto dto, CancellationToken ct)
            => FromResult(await service.UpdateAsync(User.GetUserId(), id, dto, ct));

        /// <summary>Activa o desactiva el equipo.</summary>
        [HttpPut("{id:guid}/status")]
        public async Task<ActionResult<ResponseContract<AdminTeamDetailDto>>> SetStatus(Guid id, AdminTeamStatusDto dto, CancellationToken ct)
            => FromResult(await service.SetStatusAsync(id, dto, ct));

        /// <summary>Pone a otra cuenta con rol de entrenador como responsable del equipo.</summary>
        [HttpPut("{id:guid}/coach")]
        public async Task<ActionResult<ResponseContract<AdminTeamDetailDto>>> ReassignCoach(Guid id, AdminTeamCoachDto dto, CancellationToken ct)
            => FromResult(await service.ReassignCoachAsync(User.GetUserId(), id, dto, ct));
    }

    /// <summary>ES: Back office — anuncios para los usuarios de la app.</summary>
    [Route("api/v1/admin/announcements")]
    [Tags("Back office · Anuncios")]
    [Authorize(Roles = AuthRoles.Admin)]
    public sealed class AdminAnnouncementsController(IAnnouncementService service) : ApiControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<ResponseContract<PagedResult<AnnouncementDto>>>> List([FromQuery] PageQuery query, CancellationToken ct)
            => FromResult(await service.ListAsync(query, ct));

        /// <summary>A cuántas personas les llegaría (para mostrarlo antes de enviar).</summary>
        [HttpGet("recipients")]
        public async Task<ActionResult<ResponseContract<int>>> Recipients([FromQuery] string audience, [FromQuery] Guid? organizationId, CancellationToken ct)
            => FromResult(await service.CountRecipientsAsync(audience, organizationId, ct));

        /// <summary>Envía el anuncio: notificación (y push) a cada persona; correo opcional.</summary>
        [HttpPost]
        public async Task<ActionResult<ResponseContract<AnnouncementDto>>> Send(SendAnnouncementDto dto, CancellationToken ct)
            => FromResult(await service.SendAsync(User.GetUserId(), dto, ct));
    }

    /// <summary>
    /// ES: Back office — preguntas oficiales de Teoría. Se suman al banco World Boccia (que vive en el
    /// código, solo lectura) y las ven todos los entrenadores.
    /// </summary>
    [Route("api/v1/admin/theory/questions")]
    [Tags("Back office · Teoría")]
    [Authorize(Roles = AuthRoles.Admin)]
    public sealed class AdminTheoryController(ITheoryService service) : ApiControllerBase
    {
        /// <summary>source=mine: solo las oficiales editables; official: también el banco del código.</summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<QuestionBankDto>>> Bank(
            [FromQuery] string? topic, [FromQuery] string? type, [FromQuery] string? search, [FromQuery] string? source, CancellationToken ct)
            => FromResult(await service.BankAsync(Guid.Empty, topic, type, search, source ?? "mine", ct));

        [HttpPost]
        public async Task<ActionResult<ResponseContract<QuestionDto>>> Create(SaveQuestionDto dto, CancellationToken ct)
            => FromResult(await service.CreateQuestionAsync(Guid.Empty, Official(dto), ct));

        [HttpPut("{id:guid}")]
        public async Task<ActionResult<ResponseContract<QuestionDto>>> Update(Guid id, SaveQuestionDto dto, CancellationToken ct)
            => FromResult(await service.UpdateQuestionAsync(Guid.Empty, id, Official(dto), ct));

        [HttpDelete("{id:guid}")]
        public async Task<ActionResult<ResponseContract<bool>>> Delete(Guid id, CancellationToken ct)
            => FromResult(await service.DeleteQuestionAsync(Guid.Empty, id, ct));

        private static SaveQuestionDto Official(SaveQuestionDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Topic)) dto.Topic = "Reglamento";
            return dto;
        }
    }

    /// <summary>ES: Back office — plantillas SAREMAS oficiales: las ven todos los entrenadores.</summary>
    [Route("api/v1/admin/saremas-templates")]
    [Tags("Back office · SAREMAS")]
    [Authorize(Roles = AuthRoles.Admin)]
    public sealed class AdminSaremasTemplatesController(ISaremasTemplateService service) : ApiControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<ResponseContract<List<SaremasTemplateDto>>>> List(CancellationToken ct)
            => FromResult(await service.ListAsync(Guid.Empty, ct));

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<ResponseContract<SaremasTemplateDto>>> Get(Guid id, CancellationToken ct)
            => FromResult(await service.GetAsync(Guid.Empty, id, ct));

        [HttpPost]
        public async Task<ActionResult<ResponseContract<SaremasTemplateDto>>> Create(SaremasTemplateDto dto, CancellationToken ct)
            => FromResult(await service.SaveAsync(Guid.Empty, null, dto, ct));

        [HttpPut("{id:guid}")]
        public async Task<ActionResult<ResponseContract<SaremasTemplateDto>>> Update(Guid id, SaremasTemplateDto dto, CancellationToken ct)
            => FromResult(await service.SaveAsync(Guid.Empty, id, dto, ct));

        [HttpDelete("{id:guid}")]
        public async Task<ActionResult<ResponseContract<bool>>> Delete(Guid id, CancellationToken ct)
            => FromResult(await service.DeleteAsync(Guid.Empty, id, ct));
    }

    /// <summary>ES: Back office — auditoría: qué hizo cada miembro del personal y cuándo.</summary>
    [Route("api/v1/admin/audit")]
    [Tags("Back office · Auditoría")]
    [Authorize(Roles = AuthRoles.Admin)]
    public sealed class AdminAuditController(IAdminAuditService service) : ApiControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<ResponseContract<PagedResult<AuditEntryDto>>>> Search([FromQuery] AuditQuery query, CancellationToken ct)
            => FromResult(await service.SearchAsync(query, ct));
    }

    public sealed class AdminEmailStatusDto
    {
        public bool Configured { get; set; }
        public string? FromEmail { get; set; }
        public string? FromName { get; set; }
        /// <summary>ES: api (Hostinger) | smtp.</summary>
        public string Mode { get; set; } = "smtp";
        public string? Server { get; set; }
    }

    public sealed class AdminEmailTestDto
    {
        public string To { get; set; } = string.Empty;
    }

    /// <summary>ES: Back office — estado del servicio de correo y envío de prueba.</summary>
    [Route("api/v1/admin/email")]
    [Tags("Back office · Correo")]
    [Authorize(Roles = AuthRoles.Admin)]
    public sealed class AdminEmailController(IEmailService email, IOptions<EmailSettings> settings) : ApiControllerBase
    {
        [HttpGet("status")]
        public ActionResult<ResponseContract<AdminEmailStatusDto>> Status()
        {
            var s = settings.Value;
            return FromResult(ResponseContract<AdminEmailStatusDto>.Ok(new AdminEmailStatusDto
            {
                Configured = !string.IsNullOrWhiteSpace(s.FromEmail) &&
                             (s.UseApi || !string.IsNullOrWhiteSpace(s.SmtpServer)),
                FromEmail = s.FromEmail,
                FromName = s.FromName,
                Mode = s.UseApi ? "api" : "smtp",
                Server = s.UseApi ? s.ApiBaseUrl : s.SmtpServer,
            }));
        }

        /// <summary>Envía un correo de prueba a la dirección indicada.</summary>
        [HttpPost("test")]
        public async Task<ActionResult<ResponseContract<bool>>> Test(AdminEmailTestDto dto)
        {
            var to = (dto.To ?? string.Empty).Trim();
            if (!to.Contains('@') || to.Length < 5)
                return FromResult(ResponseContract<bool>.Invalid("Escribe un correo válido."));
            var ok = await email.SendEmailNotificationAsync(new EmailNotificationDto
            {
                ToEmail = to,
                ToName = "Prueba del back office",
                Subject = "Prueba de correo · Boccia Coaching",
                HtmlBody = "<p>Este es un correo de prueba enviado desde el back office de Boccia Coaching. " +
                           "Si lo recibiste, el servicio de correo está funcionando.</p>",
            });
            return FromResult(ok
                ? ResponseContract<bool>.Ok(true, $"Correo de prueba enviado a {to}")
                : ResponseContract<bool>.Invalid("No se pudo enviar. Revisa la configuración del servicio de correo."));
        }
    }

}
