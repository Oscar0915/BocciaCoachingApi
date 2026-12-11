using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Planning;
using BocciaCoaching.Services.Planning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: Planificación del microciclo: plantillas por tipo de semana, VPM de cada atleta y
    /// generación de las sesiones de la semana según el momento del macrociclo.
    /// </summary>
    [Route("api/v1")]
    [Tags("Planificación")]
    [Authorize]
    public sealed class MicroPlanController(IMicroPlanService service) : ApiControllerBase
    {
        private bool IsAdmin => User.IsInRole(AuthRoles.Admin);

        /// <summary>
        /// Plan sugerido de la semana (sin guardar). <c>vpm</c> reemplaza el VPM calculado y
        /// <c>type</c> usa la plantilla de otro tipo de microciclo. Con <c>sessionId</c> el día de esa
        /// sesión trae lo que tiene hoy, para editarla en el planificador.
        /// </summary>
        [HttpGet("microcycles/{microcycleId:guid}/plan")]
        public async Task<ActionResult<ResponseContract<MicroPlanDto>>> Preview(
            Guid microcycleId, [FromQuery] int? vpm, [FromQuery] string? type, [FromQuery] string? day,
            [FromQuery] Guid? sessionId, CancellationToken ct)
            => FromResult(await service.PreviewAsync(User.GetUserId(), IsAdmin, microcycleId, vpm, type, ct, day, sessionId));

        /// <summary>Crea las sesiones de la semana con el plan (posiblemente editado).</summary>
        [HttpPost("microcycles/{microcycleId:guid}/plan")]
        [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin)]
        public async Task<ActionResult<ResponseContract<MicroPlanSaveResultDto>>> Save(
            Guid microcycleId, MicroPlanSaveDto dto, CancellationToken ct)
            => FromResult(await service.SaveAsync(User.GetUserId(), IsAdmin, microcycleId, dto, ct));

        /// <summary>
        /// Marca un día de la semana: festivo (la secuencia de sesiones corre al siguiente día de
        /// entrenamiento), partido simulado o evaluación. Sin cuerpo (DELETE) quita la marca.
        /// </summary>
        [HttpPut("microcycles/{microcycleId:guid}/marks/{day}")]
        [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin)]
        public async Task<ActionResult<ResponseContract<MicroDayMarkResultDto>>> SetMark(
            Guid microcycleId, string day, MicroDayMarkDto dto, CancellationToken ct)
            => FromResult(await service.SetDayMarkAsync(User.GetUserId(), IsAdmin, microcycleId, day, dto, ct));

        [HttpDelete("microcycles/{microcycleId:guid}/marks/{day}")]
        [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin)]
        public async Task<ActionResult<ResponseContract<MicroDayMarkResultDto>>> DeleteMark(
            Guid microcycleId, string day, CancellationToken ct)
            => FromResult(await service.SetDayMarkAsync(User.GetUserId(), IsAdmin, microcycleId, day, null, ct));

        /// <summary>Alertas al planificar: bienestar del atleta e histórico de sus evaluaciones.</summary>
        [HttpGet("athletes/{athleteId:guid}/planning-alerts")]
        [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin)]
        public async Task<ActionResult<ResponseContract<PlanningAlertsDto>>> Alerts(
            Guid athleteId, [FromQuery] DateTime? date, CancellationToken ct)
            => FromResult(await service.AlertsAsync(User.GetUserId(), IsAdmin, athleteId, date, ct));

        /// <summary>Plantillas del entrenador (las suyas o las de por defecto) para cada tipo de semana.</summary>
        [HttpGet("micro-templates")]
        [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin)]
        public async Task<ActionResult<ResponseContract<List<MicroTemplateDto>>>> GetTemplates(CancellationToken ct)
            => FromResult(await service.GetTemplatesAsync(User.GetUserId(), ct));

        /// <summary>Guarda la plantilla propia del entrenador para un tipo de semana.</summary>
        [HttpPut("micro-templates/{typeKey}")]
        [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin)]
        public async Task<ActionResult<ResponseContract<MicroTemplateDto>>> SaveTemplate(
            string typeKey, MicroTemplateDto dto, CancellationToken ct)
            => FromResult(await service.SaveTemplateAsync(User.GetUserId(), typeKey, dto, ct));

        /// <summary>Vuelve a la plantilla por defecto.</summary>
        [HttpDelete("micro-templates/{typeKey}")]
        [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin)]
        public async Task<ActionResult<ResponseContract<MicroTemplateDto>>> ResetTemplate(string typeKey, CancellationToken ct)
            => FromResult(await service.ResetTemplateAsync(User.GetUserId(), typeKey, ct));

        /// <summary>VPM base del atleta (o el sugerido por su categoría).</summary>
        [HttpGet("athletes/{athleteId:guid}/vpm")]
        public async Task<ActionResult<ResponseContract<AthleteVpmDto>>> GetVpm(Guid athleteId, CancellationToken ct)
            => FromResult(await service.GetVpmAsync(User.GetUserId(), IsAdmin, athleteId, ct));

        /// <summary>Define el VPM base del atleta (lanzamientos de una sesión al 100 %).</summary>
        [HttpPut("athletes/{athleteId:guid}/vpm")]
        [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin)]
        public async Task<ActionResult<ResponseContract<AthleteVpmDto>>> SetVpm(
            Guid athleteId, SetAthleteVpmDto dto, CancellationToken ct)
            => FromResult(await service.SetVpmAsync(User.GetUserId(), IsAdmin, athleteId, dto, ct));

        /// <summary>
        /// Prueba de tiempo del atleta (10 bolas: acomodarse, gesto y recoger), sesión de referencia
        /// y VPM calculado = minutos de lanzamiento × 60 ÷ segundos por bola.
        /// </summary>
        [HttpGet("athletes/{athleteId:guid}/throw-time")]
        public async Task<ActionResult<ResponseContract<AthleteThrowTimeDto>>> GetThrowTime(Guid athleteId, CancellationToken ct)
            => FromResult(await service.GetThrowTimeAsync(User.GetUserId(), IsAdmin, athleteId, ct));

        /// <summary>Registra una prueba de tiempo (los 10 lanzamientos cronometrados).</summary>
        [HttpPost("athletes/{athleteId:guid}/throw-time/tests")]
        [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin)]
        public async Task<ActionResult<ResponseContract<AthleteThrowTimeDto>>> SaveThrowTimeTest(
            Guid athleteId, SaveThrowTimeTestDto dto, CancellationToken ct)
            => FromResult(await service.SaveThrowTimeTestAsync(User.GetUserId(), IsAdmin, athleteId, dto, ct));

        /// <summary>Duración de la sesión del atleta y minutos de física general, teórica y psicológica.</summary>
        [HttpPut("athletes/{athleteId:guid}/throw-time/session")]
        [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin)]
        public async Task<ActionResult<ResponseContract<AthleteThrowTimeDto>>> SaveSessionReference(
            Guid athleteId, SessionReferenceDto dto, CancellationToken ct)
            => FromResult(await service.SaveSessionReferenceAsync(User.GetUserId(), IsAdmin, athleteId, dto, ct));

        /// <summary>VPM de todos los atletas de un equipo.</summary>
        [HttpGet("teams/{teamId:guid}/vpm")]
        [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin)]
        public async Task<ActionResult<ResponseContract<List<AthleteVpmDto>>>> GetTeamVpm(Guid teamId, CancellationToken ct)
            => FromResult(await service.GetTeamVpmAsync(User.GetUserId(), IsAdmin, teamId, ct));
    }
}
