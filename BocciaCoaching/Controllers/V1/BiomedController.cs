using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Biomedical;
using BocciaCoaching.Services.Wellness;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: Equipo biomédico de las entidades (fisioterapeuta, médico, preparador físico, psicólogo):
    /// bienestar de los atletas que lo autorizan, problemas de salud (lesiones y enfermedades con los
    /// campos del consenso del COI), notas clínicas y antecedentes. "Hoy" sale de la cabecera
    /// <c>X-Time-Zone</c>, como en el cuestionario de bienestar.
    /// </summary>
    [Route("api/v1/biomed")]
    [Tags("Equipo biomédico")]
    [Authorize(Roles = AuthRoles.Biomedical)]
    public sealed class BiomedController(IBiomedService service, IOptions<WellnessOptions> options, TimeProvider time) : ApiControllerBase
    {
        private DateTime Today => TimeZoneInfo.ConvertTime(time.GetUtcNow(),
            WellnessRequester.ResolveTimeZone(Request.Headers[WellnessRequester.TimeZoneHeader].ToString(), options.Value.DefaultTimeZone)).Date;

        /// <summary>Entidades en cuyo equipo biomédico estoy, con mi especialidad.</summary>
        [HttpGet("me")]
        public async Task<ActionResult<ResponseContract<List<BiomedMembershipDto>>>> Me(CancellationToken ct)
            => FromResult(await service.MyMembershipsAsync(User.GetUserId(), ct));

        /// <summary>Atletas que atiendo, por prioridad (rojo, amarillo, lesión activa, sin responder...).</summary>
        [HttpGet("organizations/{orgId:guid}/athletes")]
        public async Task<ActionResult<ResponseContract<List<BiomedAthleteRowDto>>>> Athletes(Guid orgId, CancellationToken ct)
            => FromResult(await service.AthletesAsync(User.GetUserId(), orgId, Today, ct));

        /// <summary>Ficha del atleta: bienestar de 14 días, antecedentes, problemas de salud y notas.</summary>
        [HttpGet("organizations/{orgId:guid}/athletes/{athleteId:guid}")]
        public async Task<ActionResult<ResponseContract<BiomedAthleteDetailDto>>> Athlete(Guid orgId, Guid athleteId, CancellationToken ct)
            => FromResult(await service.AthleteAsync(User.GetUserId(), orgId, athleteId, Today, ct));

        [HttpPost("organizations/{orgId:guid}/athletes/{athleteId:guid}/problems")]
        public async Task<ActionResult<ResponseContract<HealthProblemDto>>> CreateProblem(Guid orgId, Guid athleteId, SaveHealthProblemDto dto, CancellationToken ct)
            => FromResult(await service.CreateProblemAsync(User.GetUserId(), orgId, athleteId, dto, Today, ct));

        /// <summary>Corrige el registro o cambia la disponibilidad (lleva la cuenta de días de baja).</summary>
        [HttpPut("problems/{problemId:guid}")]
        public async Task<ActionResult<ResponseContract<HealthProblemDto>>> UpdateProblem(Guid problemId, SaveHealthProblemDto dto, CancellationToken ct)
            => FromResult(await service.UpdateProblemAsync(User.GetUserId(), problemId, dto, Today, ct));

        /// <summary>Da de alta: queda la gravedad según los días de baja.</summary>
        [HttpPost("problems/{problemId:guid}/close")]
        public async Task<ActionResult<ResponseContract<HealthProblemDto>>> CloseProblem(Guid problemId, CloseHealthProblemDto dto, CancellationToken ct)
            => FromResult(await service.CloseProblemAsync(User.GetUserId(), problemId, dto, Today, ct));

        /// <summary>Nota clínica (SOAP). Una nota de alta cierra la lesión vinculada.</summary>
        [HttpPost("organizations/{orgId:guid}/athletes/{athleteId:guid}/notes")]
        public async Task<ActionResult<ResponseContract<ClinicalNoteDto>>> CreateNote(Guid orgId, Guid athleteId, SaveClinicalNoteDto dto, CancellationToken ct)
            => FromResult(await service.CreateNoteAsync(User.GetUserId(), orgId, athleteId, dto, Today, ct));

        /// <summary>Corrige una nota (solo quien la escribió).</summary>
        [HttpPut("notes/{noteId:guid}")]
        public async Task<ActionResult<ResponseContract<ClinicalNoteDto>>> UpdateNote(Guid noteId, SaveClinicalNoteDto dto, CancellationToken ct)
            => FromResult(await service.UpdateNoteAsync(User.GetUserId(), noteId, dto, ct));

        [HttpPut("organizations/{orgId:guid}/athletes/{athleteId:guid}/background")]
        public async Task<ActionResult<ResponseContract<ClinicalBackgroundDto>>> SaveBackground(Guid orgId, Guid athleteId, ClinicalBackgroundDto dto, CancellationToken ct)
            => FromResult(await service.SaveBackgroundAsync(User.GetUserId(), orgId, athleteId, dto, ct));
    }

    /// <summary>ES: El atleta decide qué profesionales del equipo biomédico de su entidad ven su salud.</summary>
    [Route("api/v1/me/biomed")]
    [Tags("Equipo biomédico")]
    [Authorize]
    public sealed class MyBiomedController(IBiomedService service) : ApiControllerBase
    {
        /// <summary>Profesionales de mis entidades y si los autoricé (pending, granted, declined, revoked).</summary>
        [HttpGet("consents")]
        public async Task<ActionResult<ResponseContract<List<MyBiomedConsentDto>>>> Consents(CancellationToken ct)
            => FromResult(await service.MyConsentsAsync(User.GetUserId(), ct));

        /// <summary>Autoriza o quita la autorización a un profesional.</summary>
        [HttpPut("consents")]
        public async Task<ActionResult<ResponseContract<List<MyBiomedConsentDto>>>> Decide(DecideBiomedConsentDto dto, CancellationToken ct)
            => FromResult(await service.DecideAsync(User.GetUserId(), dto, ct));
    }

    /// <summary>
    /// ES: Lo que el entrenador (o la entidad) ve de la salud de sus atletas: solo la disponibilidad para
    /// entrenar y la indicación del equipo biomédico, sin diagnóstico.
    /// </summary>
    [Tags("Equipo biomédico")]
    [Authorize]
    public sealed class HealthRestrictionsController(IBiomedService service) : ApiControllerBase
    {
        [HttpGet("api/v1/athletes/{athleteId:guid}/health-restrictions")]
        public async Task<ActionResult<ResponseContract<List<AthleteRestrictionDto>>>> Athlete(Guid athleteId, CancellationToken ct)
            => FromResult(await service.AthleteRestrictionsAsync(User.GetUserId(), User.IsAdmin(), athleteId, ct));

        [HttpGet("api/v1/teams/{teamId:guid}/health-restrictions")]
        public async Task<ActionResult<ResponseContract<List<AthleteRestrictionDto>>>> Team(Guid teamId, CancellationToken ct)
            => FromResult(await service.TeamRestrictionsAsync(User.GetUserId(), User.IsAdmin(), teamId, ct));
    }
}
