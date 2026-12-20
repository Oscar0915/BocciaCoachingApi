using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.AssessSaremas;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AssessSaremasController : ControllerBase
    {
        private readonly IAssessSaremasService _service;
        private readonly IAccessGuard _access;

        public AssessSaremasController(IAssessSaremasService service, IAccessGuard access)
        {
            _service = service;
            _access = access;
        }

        /// <summary>
        /// Crear una nueva evaluación SAREMAS+
        /// </summary>
        [Microsoft.AspNetCore.Authorization.Authorize(Roles = BocciaCoaching.Infrastructure.Auth.AuthRoles.Coach + "," + BocciaCoaching.Infrastructure.Auth.AuthRoles.Admin)] // ES: solo el entrenador crea evaluaciones
        [HttpPost("AddEvaluation")]
        public async Task<ActionResult<ResponseContract<ResponseAddSaremasDto>>> AddEvaluation(AddSaremasEvaluationDto dto)
        {
            if (!(await _access.CanManageTeamAsync(User, dto.TeamId, HttpContext.RequestAborted) && _access.IsSelfOrAdmin(User, dto.CoachId))) return this.Denied<ResponseAddSaremasDto>();
            var result = await _service.CreateEvaluation(dto);
            return Ok(result);
        }

        /// <summary>
        /// Asignar atletas a la evaluación SAREMAS+
        /// </summary>
        [HttpPost("AthletesToEvaluated")]
        public async Task<ActionResult<ResponseContract<SaremasAthleteEvaluation>>> AthletesToEvaluated(RequestAddAthleteToSaremasDto dto)
        {
            if (!(await _access.CanManageEvaluationAsync(User, EvaluationKind.Saremas, dto.SaremasEvalId, HttpContext.RequestAborted))) return this.Denied<SaremasAthleteEvaluation>();
            var result = await _service.AddAthleteToEvaluation(dto);
            return Ok(result);
        }

        /// <summary>
        /// Registrar un lanzamiento individual de SAREMAS+
        /// </summary>
        [HttpPost("AddDetailsToEvaluation")]
        public async Task<ActionResult<ResponseContract<bool>>> AddDetailsToEvaluation(RequestAddSaremasDetailDto dto)
        {
            if (!(await _access.CanManageEvaluationAsync(User, EvaluationKind.Saremas, dto.SaremasEvalId, HttpContext.RequestAborted))) return this.Denied<bool>();
            var result = await _service.AddThrowDetail(dto);
            return Ok(result);
        }

        /// <summary>
        /// Obtener la evaluación SAREMAS+ activa para un equipo y coach
        /// </summary>
        [HttpGet("GetActiveEvaluation/{teamId}/{coachId}")]
        public async Task<ActionResult<ResponseContract<ActiveSaremasEvaluationDto>>> GetActiveEvaluation(Guid teamId, Guid coachId)
        {
            if (!(await _access.CanViewTeamAsync(User, teamId, HttpContext.RequestAborted))) return this.Denied<ActiveSaremasEvaluationDto>();
            var result = await _service.GetActiveEvaluation(teamId, coachId);
            return Ok(result);
        }

        /// <summary>
        /// Actualizar el estado de una evaluación SAREMAS+
        /// </summary>
        [HttpPut("UpdateState")]
        public async Task<ActionResult<ResponseContract<bool>>> UpdateState(UpdateSaremasStateDto dto)
        {
            if (!(await _access.CanManageEvaluationAsync(User, EvaluationKind.Saremas, dto.Id, HttpContext.RequestAborted))) return this.Denied<bool>();
            var result = await _service.UpdateState(dto);
            return Ok(result);
        }

        /// <summary>
        /// Cancelar una evaluación SAREMAS+
        /// </summary>
        [HttpPost("Cancel")]
        public async Task<ActionResult<ResponseContract<bool>>> Cancel(CancelSaremasDto dto)
        {
            if (!(await _access.CanManageEvaluationAsync(User, EvaluationKind.Saremas, dto.SaremasEvalId, HttpContext.RequestAborted))) return this.Denied<bool>();
            var result = await _service.CancelEvaluation(dto);
            return Ok(result);
        }

        /// <summary>
        /// Obtener todas las evaluaciones SAREMAS+ de un equipo
        /// </summary>
        [HttpGet("GetTeamEvaluations/{teamId}")]
        public async Task<ActionResult<ResponseContract<List<SaremasEvaluationSummaryDto>>>> GetTeamEvaluations(Guid teamId)
        {
            if (!(await _access.CanViewTeamAsync(User, teamId, HttpContext.RequestAborted))) return this.Denied<List<SaremasEvaluationSummaryDto>>();
            var result = await _service.GetTeamEvaluations(teamId);
            return Ok(result);
        }

        /// <summary>
        /// Obtener el detalle completo de una evaluación SAREMAS+
        /// </summary>
        [HttpGet("GetEvaluationDetails/{saremasEvalId}")]
        public async Task<ActionResult<ResponseContract<SaremasEvaluationDetailsDto>>> GetEvaluationDetails(Guid saremasEvalId)
        {
            if (!(await _access.CanViewEvaluationAsync(User, EvaluationKind.Saremas, saremasEvalId, HttpContext.RequestAborted))) return this.Denied<SaremasEvaluationDetailsDto>();
            var result = await _service.GetEvaluationDetails(saremasEvalId);
            // Quien salió del equipo ya no aparece en sus resultados (la evaluación sigue siendo suya).
            var hidden = await _access.HiddenAthletesAsync(User, EvaluationKind.Saremas, saremasEvalId, HttpContext.RequestAborted);
            if (result.Data is { } d && hidden.Count > 0)
            {
                d.Athletes?.RemoveAll(x => hidden.Contains(x.AthleteId));
                d.Throws?.RemoveAll(x => hidden.Contains(x.AthleteId));
            }
            return Ok(result);
        }

        /// <summary>
        /// Obtener estadísticas desglosadas de una evaluación SAREMAS+
        /// </summary>
        [HttpGet("GetEvaluationStatistics/{saremasEvalId}")]
        public async Task<ActionResult<ResponseContract<SaremasStatisticsDto>>> GetEvaluationStatistics(Guid saremasEvalId)
        {
            if (!(await _access.CanViewEvaluationAsync(User, EvaluationKind.Saremas, saremasEvalId, HttpContext.RequestAborted))) return this.Denied<SaremasStatisticsDto>();
            var result = await _service.GetEvaluationStatistics(saremasEvalId);
            return Ok(result);
        }

        /// <summary>
        /// Obtener el historial de evaluaciones SAREMAS+ de un atleta
        /// </summary>
        [HttpGet("GetAthleteHistory/{athleteId}")]
        public async Task<ActionResult<ResponseContract<SaremasAthleteHistoryDto>>> GetAthleteHistory(Guid athleteId)
        {
            if (!(await _access.CanViewAthleteAsync(User, athleteId, HttpContext.RequestAborted))) return this.Denied<SaremasAthleteHistoryDto>();
            var result = await _service.GetAthleteHistory(athleteId);
            return Ok(result);
        }

        /// <summary>
        /// Verifica si un entrenador ya ha generado alguna evaluación SAREMAS+
        /// </summary>
        /// <param name="coachId">ID del entrenador a consultar</param>
        /// <returns>Indica si tiene evaluaciones y el total generado</returns>
        [HttpGet("CoachHasEvaluations/{coachId}")]
        public async Task<ActionResult<ResponseContract<CoachHasSaremasEvaluationsDto>>> CoachHasEvaluations(Guid coachId)
        {
            if (!(_access.IsSelfOrAdmin(User, coachId))) return this.Denied<CoachHasSaremasEvaluationsDto>();
            var result = await _service.CoachHasEvaluations(coachId);
            return Ok(result);
        }
    }
}

