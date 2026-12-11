using BocciaCoaching.Data;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Macrocycle;
using BocciaCoaching.Services.Interfaces;
using BocciaCoaching.Services.Planning;
using BocciaCoaching.Utils;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/[controller]")]
    public class MacrocycleController : ControllerBase
    {
        private readonly IMacrocycleService _service;
        private readonly IMacrocycleCollabService _collab;
        private readonly ApplicationDbContext _context;
        private readonly IAccessGuard _access;

        public MacrocycleController(IMacrocycleService service, IMacrocycleCollabService collab, ApplicationDbContext context, IAccessGuard access)
        {
            _service = service;
            _collab = collab;
            _context = context;
            _access = access;
        }

        // ── Un macro por atleta: solo quien lo edita lo cambia ─────────

        /// <summary>ES: Mensaje si el usuario no edita el macro (los demás proponen cambios); null si puede.</summary>
        private async Task<string?> DenyAsync(Guid? macroId)
        {
            if (macroId is not { } id || id == Guid.Empty) return null; // lo valida el servicio
            return await _collab.DenyEditAsync(User.GetUserId(), id, HttpContext.RequestAborted);
        }

        private Task<Guid?> MacroOfEvent(Guid eventId) =>
            _context.MacrocycleEvents.AsNoTracking().Where(e => e.MacrocycleEventId == eventId).Select(e => (Guid?)e.MacrocycleId).FirstOrDefaultAsync();
        private Task<Guid?> MacroOfMicro(Guid microId) =>
            _context.Microcycles.AsNoTracking().Where(e => e.MicrocycleId == microId).Select(e => (Guid?)e.MacrocycleId).FirstOrDefaultAsync();
        private Task<Guid?> MacroOfPeriod(Guid periodId) =>
            _context.MacrocyclePeriods.AsNoTracking().Where(e => e.MacrocyclePeriodId == periodId).Select(e => (Guid?)e.MacrocycleId).FirstOrDefaultAsync();
        private Task<Guid?> MacroOfMeso(Guid mesoId) =>
            _context.Mesocycles.AsNoTracking().Where(e => e.MesocycleId == mesoId).Select(e => (Guid?)e.MacrocycleId).FirstOrDefaultAsync();

        private bool IsAdmin => User.IsInRole(AuthRoles.Admin);

        /// <summary>ES: Ve el macro su entrenador, quien colabora en él, el atleta o un Admin.</summary>
        private async Task<bool> CanViewMacroAsync(Guid macroId) =>
            IsAdmin || await _collab.CanViewAsync(User.GetUserId(), macroId, HttpContext.RequestAborted);

        /// <summary>
        /// Crear un macrociclo completo (con eventos, y opcionalmente mesociclos y microciclos).
        /// Si no se proporcionan mesociclos/microciclos, el backend los calcula automáticamente.
        /// </summary>
        [HttpPost("Create")]
        public async Task<ActionResult<ResponseContract<MacrocycleResponseDto>>> Create(CreateMacrocycleDto dto)
        {
            // Quien lo crea es quien lo edita.
            if (!IsAdmin) dto.CoachId = User.GetUserId();
            // Solo para un atleta y un equipo que el entrenador tiene a cargo.
            var ct = HttpContext.RequestAborted;
            if (!IsAdmin &&
                ((dto.TeamId != Guid.Empty && !await _access.CanManageTeamAsync(User, dto.TeamId, ct)) ||
                 (dto.AthleteId != Guid.Empty && !await _access.CanViewAthleteAsync(User, dto.AthleteId, ct))))
                return this.Denied<MacrocycleResponseDto>();
            var result = await _service.CreateMacrocycle(dto);
            return Ok(result);
        }

        /// <summary>
        /// Obtener todos los macrociclos de un atleta
        /// </summary>
        [HttpGet("GetByAthlete/{athleteId}")]
        public async Task<ActionResult<ResponseContract<List<MacrocycleSummaryDto>>>> GetByAthlete(Guid athleteId)
        {
            if (!(await _access.CanViewAthleteAsync(User, athleteId, HttpContext.RequestAborted))) return this.Denied<List<MacrocycleSummaryDto>>();
            var result = await _service.GetByAthlete(athleteId);
            return Ok(result);
        }

        /// <summary>
        /// Obtener todos los macrociclos de un equipo
        /// </summary>
        [HttpGet("GetByTeam/{teamId}")]
        public async Task<ActionResult<ResponseContract<List<MacrocycleSummaryDto>>>> GetByTeam(Guid teamId)
        {
            if (!(await _access.CanViewTeamAsync(User, teamId, HttpContext.RequestAborted))) return this.Denied<List<MacrocycleSummaryDto>>();
            var result = await _service.GetByTeam(teamId);
            return Ok(result);
        }

        /// <summary>
        /// Obtener un macrociclo completo con todas sus sub-entidades
        /// </summary>
        [HttpGet("GetById/{macrocycleId}")]
        public async Task<ActionResult<ResponseContract<MacrocycleResponseDto>>> GetById(Guid macrocycleId)
        {
            if (!(await CanViewMacroAsync(macrocycleId))) return this.Denied<MacrocycleResponseDto>();
            var result = await _service.GetById(macrocycleId);
            return Ok(result);
        }

        /// <summary>
        /// Actualizar un macrociclo (recalcula períodos, mesociclos y microciclos)
        /// </summary>
        [HttpPut("Update")]
        public async Task<ActionResult<ResponseContract<MacrocycleResponseDto>>> Update(UpdateMacrocycleDto dto)
        {
            if (await DenyAsync(dto.MacrocycleId) is { } deny) return Ok(ResponseContract<MacrocycleResponseDto>.Fail(deny));
            var current = await _context.Macrocycles.AsNoTracking().Where(m => m.MacrocycleId == dto.MacrocycleId)
                .Select(m => new { m.CoachId }).FirstOrDefaultAsync();
            if (current != null) dto.CoachId = current.CoachId; // la edición solo cambia al pasarla
            var result = await _service.UpdateMacrocycle(dto);
            return Ok(result);
        }

        /// <summary>
        /// Eliminar un macrociclo y todas sus sub-entidades
        /// </summary>
        [HttpDelete("Delete/{macrocycleId}")]
        public async Task<ActionResult<ResponseContract<bool>>> Delete(Guid macrocycleId)
        {
            if (await DenyAsync(macrocycleId) is { } deny) return Ok(ResponseContract<bool>.Fail(deny));
            var result = await _service.DeleteMacrocycle(macrocycleId);
            return Ok(result);
        }

        /// <summary>
        /// Agregar un evento al macrociclo y recalcular estructura
        /// </summary>
        [HttpPost("AddEvent")]
        public async Task<ActionResult<ResponseContract<MacrocycleResponseDto>>> AddEvent(AddMacrocycleEventDto dto)
        {
            if (await DenyAsync(dto.MacrocycleId) is { } deny) return Ok(ResponseContract<MacrocycleResponseDto>.Fail(deny));
            var result = await _service.AddEvent(dto);
            return Ok(result);
        }

        /// <summary>
        /// Actualizar un evento existente y recalcular estructura
        /// </summary>
        [HttpPut("UpdateEvent")]
        public async Task<ActionResult<ResponseContract<MacrocycleResponseDto>>> UpdateEvent(UpdateMacrocycleEventDto dto)
        {
            if (await DenyAsync(await MacroOfEvent(dto.MacrocycleEventId) ?? dto.MacrocycleId) is { } deny)
                return Ok(ResponseContract<MacrocycleResponseDto>.Fail(deny));
            var result = await _service.UpdateEvent(dto);
            return Ok(result);
        }

        /// <summary>
        /// Eliminar un evento y recalcular estructura
        /// </summary>
        [HttpDelete("DeleteEvent/{eventId}")]
        public async Task<ActionResult<ResponseContract<MacrocycleResponseDto>>> DeleteEvent(Guid eventId)
        {
            if (await DenyAsync(await MacroOfEvent(eventId)) is { } deny) return Ok(ResponseContract<MacrocycleResponseDto>.Fail(deny));
            var result = await _service.DeleteEvent(eventId);
            return Ok(result);
        }

        /// <summary>
        /// Actualizar un microciclo individual (distribución de entrenamiento, pico de rendimiento)
        /// </summary>
        [HttpPut("UpdateMicrocycle")]
        public async Task<ActionResult<ResponseContract<bool>>> UpdateMicrocycle(UpdateMicrocycleDto dto)
        {
            if (await DenyAsync(await MacroOfMicro(dto.MicrocycleId) ?? dto.MacrocycleId) is { } deny) return Ok(ResponseContract<bool>.Fail(deny));
            var result = await _service.UpdateMicrocycle(dto);
            return Ok(result);
        }

        /// <summary>
        /// Obtener todos los macrociclos creados por un coach
        /// </summary>
        [HttpGet("GetCoachMacrocycles/{coachId}")]
        public async Task<ActionResult<ResponseContract<List<MacrocycleSummaryDto>>>> GetCoachMacrocycles(Guid coachId)
        {
            if (!(_access.IsSelfOrAdmin(User, coachId))) return this.Denied<List<MacrocycleSummaryDto>>();
            var result = await _service.GetCoachMacrocycles(coachId);
            return Ok(result);
        }

        /// <summary>
        /// Duplicar un macrociclo para otro atleta o período
        /// </summary>
        [HttpPost("Duplicate/{macrocycleId}")]
        public async Task<ActionResult<ResponseContract<MacrocycleResponseDto>>> Duplicate(Guid macrocycleId, DuplicateMacrocycleDto dto)
        {
            if (!(await CanViewMacroAsync(macrocycleId))) return this.Denied<MacrocycleResponseDto>();
            if (dto.NewAthleteId != Guid.Empty && !await _access.CanViewAthleteAsync(User, dto.NewAthleteId, HttpContext.RequestAborted))
                return this.Denied<MacrocycleResponseDto>();
            var result = await _service.DuplicateMacrocycle(macrocycleId, dto);
            return Ok(result);
        }

        /// <summary>
        /// Actualizar los días (porcentajes de lanzamiento por día de la semana) de un microciclo concreto.
        /// Reemplaza completamente los días actuales. Se puede usar para personalizar los días
        /// heredados del tipo de microciclo.
        /// </summary>
        /// <summary>
        /// Lista liviana de los macrociclos del equipo (datos generales, eventos, etapas y conteos).
        /// Pensada para la pantalla de lista: el detalle completo se pide con GetById al abrirlo.
        /// </summary>
        [HttpGet("GetTeamOverview/{teamId}")]
        public async Task<ActionResult<ResponseContract<List<MacrocycleOverviewDto>>>> GetTeamOverview(Guid teamId)
            
        {
            if (!(await _access.CanViewTeamAsync(User, teamId, HttpContext.RequestAborted))) return this.Denied<List<MacrocycleOverviewDto>>();
            return Ok(await _service.GetTeamOverview(teamId));
        }

        /// <summary>Replanifica con el modelo "bloques" (ATR) o "clasico". Conserva sesiones y ajustes manuales.</summary>
        [HttpPut("ChangePlanningModel")]
        public async Task<ActionResult<ResponseContract<MacrocycleResponseDto>>> ChangePlanningModel(ChangePlanningModelDto dto)
        {
            if (await DenyAsync(dto.MacrocycleId) is { } deny) return Ok(ResponseContract<MacrocycleResponseDto>.Fail(deny));
            return Ok(await _service.ChangePlanningModel(dto));
        }

        [HttpPut("UpdatePeriod")]
        public async Task<ActionResult<ResponseContract<MacrocycleResponseDto>>> UpdatePeriod(UpdateMacrocyclePeriodDto dto)
        {
            if (await DenyAsync(await MacroOfPeriod(dto.MacrocyclePeriodId)) is { } deny) return Ok(ResponseContract<MacrocycleResponseDto>.Fail(deny));
            return Ok(await _service.UpdatePeriod(dto));
        }

        /// <summary>Cambia nombre, tipo u objetivo de un mesociclo.</summary>
        [HttpPut("UpdateMesocycle")]
        public async Task<ActionResult<ResponseContract<MacrocycleResponseDto>>> UpdateMesocycle(UpdateMesocycleDto dto)
        {
            if (await DenyAsync(await MacroOfMeso(dto.MesocycleId)) is { } deny) return Ok(ResponseContract<MacrocycleResponseDto>.Fail(deny));
            return Ok(await _service.UpdateMesocycle(dto));
        }

        /// <summary>
        /// Actualizar los días de un microciclo concreto (ver UpdateMicycleDays).
        /// </summary>
        [HttpPut("UpdateMicycleDays")]
        public async Task<ActionResult<ResponseContract<bool>>> UpdateMicycleDays(UpdateMicycleDaysDto dto)
        {
            if (await DenyAsync(await MacroOfMicro(dto.MicrocycleId)) is { } deny) return Ok(ResponseContract<bool>.Fail(deny));
            var result = await _service.UpdateMicycleDays(dto);
            return Ok(result);
        }
    }
}

