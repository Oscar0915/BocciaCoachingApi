using Microsoft.AspNetCore.Authorization;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.AssessDirection;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AssessDirectionController : ControllerBase
    {
        private readonly IAssessDirectionService _assessDirectionService;
        private readonly IAccessGuard _access;

        public AssessDirectionController(IAssessDirectionService assessDirectionService, IAccessGuard access)
        {
            _assessDirectionService = assessDirectionService;
            _access = access;
        }

        /// <summary>
        /// Crear una nueva evaluación de control de dirección
        /// </summary>
        [Microsoft.AspNetCore.Authorization.Authorize(Roles = BocciaCoaching.Infrastructure.Auth.AuthRoles.Coach + "," + BocciaCoaching.Infrastructure.Auth.AuthRoles.Admin)] // ES: solo el entrenador crea evaluaciones
        [HttpPost("AddEvaluation")]
        public async Task<ActionResult<ResponseContract<ResponseAddAssessDirectionDto>>> NewEvaluation(
            AddAssessDirectionDto dto)
        {
            if (!(await _access.CanManageTeamAsync(User, dto.TeamId, HttpContext.RequestAborted) && _access.IsSelfOrAdmin(User, dto.CoachId))) return this.Denied<ResponseAddAssessDirectionDto>();
            var result = await _assessDirectionService.CreateEvaluation(dto);
            return Ok(result);
        }

        /// <summary>
        /// Agregar un atleta a la evaluación de dirección
        /// </summary>
        [HttpPost("AthletesToEvaluated")]
        public async Task<ActionResult<ResponseContract<AthletesToEvaluatedDirection>>> AthletesToEvaluated(
            RequestAddAthleteToDirectionEvaluationDto dto)
        {
            if (!(await _access.CanManageEvaluationAsync(User, EvaluationKind.Direction, dto.AssessDirectionId, HttpContext.RequestAborted))) return this.Denied<AthletesToEvaluatedDirection>();
            var result = await _assessDirectionService.AgregarAtletaAEvaluacion(dto);
            return Ok(result);
        }

        /// <summary>
        /// Agregar el detalle de un lanzamiento de la prueba de control de dirección.
        /// Son 24 lanzamientos: 8 a 3m, 8 a 6m, 8 a 9m.
        /// 4 desde box derecho y 4 desde box izquierdo por distancia.
        /// </summary>
        [HttpPost("AddDetailsToEvaluation")]
        public async Task<ActionResult<bool>> AddDetailsToEvaluation(
            RequestAddDetailToDirectionEvaluation dto)
        {
            if (!(await _access.CanManageEvaluationAsync(User, EvaluationKind.Direction, dto.AssessDirectionId, HttpContext.RequestAborted))) return this.Denied<bool>();
            var result = await _assessDirectionService.AgregarDetalleDeEvaluacion(dto);
            return Ok(result);
        }

        /// <summary>
        /// Valida si hay una evaluación de dirección activa y devuelve toda la información
        /// </summary>
        [HttpGet("GetActiveEvaluation/{teamId}/{coachId}")]
        public async Task<ActionResult<ResponseContract<ActiveDirectionEvaluationDto>>> GetActiveEvaluation(
            Guid teamId, Guid coachId)
        {
            if (!(await _access.CanViewTeamAsync(User, teamId, HttpContext.RequestAborted))) return this.Denied<ActiveDirectionEvaluationDto>();
            var result = await _assessDirectionService.GetActiveEvaluationWithDetails(teamId, coachId);
            return Ok(result);
        }

        /// <summary>
        /// Endpoint de debugging para verificar datos de evaluaciones de dirección
        /// </summary>
        [Authorize(Roles = AuthRoles.Admin)]
        [HttpGet("DebugEvaluations/{teamId}")]
        public async Task<ActionResult> DebugEvaluations(Guid teamId)
        {
            var debugInfo = await _assessDirectionService.GetEvaluationDebugInfo(teamId);
            return Ok(debugInfo);
        }

        /// <summary>
        /// Actualizar el estado de una evaluación de dirección (A=Activa, T=Terminada, C=Cancelada)
        /// </summary>
        [HttpPut("UpdateState")]
        public async Task<ActionResult<ResponseContract<bool>>> UpdateEvaluationState(
            UpdateAssessDirectionDto updateDto)
        {
            if (!(await _access.CanManageEvaluationAsync(User, EvaluationKind.Direction, updateDto.Id, HttpContext.RequestAborted))) return this.Denied<bool>();
            var result = await _assessDirectionService.UpdateEvaluationState(updateDto);
            return Ok(result);
        }

        /// <summary>
        /// Cancela una evaluación de dirección (sólo el coach creador puede cancelar)
        /// </summary>
        [HttpPost("Cancel")]
        public async Task<ActionResult<ResponseContract<bool>>> CancelEvaluation(
            CancelAssessDirectionDto cancelDto)
        {
            if (!(await _access.CanManageEvaluationAsync(User, EvaluationKind.Direction, cancelDto.AssessDirectionId, HttpContext.RequestAborted))) return this.Denied<bool>();
            var result = await _assessDirectionService.CancelEvaluation(cancelDto);
            return Ok(result);
        }

        /// <summary>
        /// Obtener todas las evaluaciones de dirección de un equipo
        /// </summary>
        [HttpGet("GetTeamEvaluations/{teamId}")]
        public async Task<ActionResult<ResponseContract<List<DirectionEvaluationSummaryDto>>>> GetTeamEvaluations(
            Guid teamId)
        {
            if (!(await _access.CanViewTeamAsync(User, teamId, HttpContext.RequestAborted))) return this.Denied<List<DirectionEvaluationSummaryDto>>();
            var result = await _assessDirectionService.GetTeamEvaluations(teamId);
            return Ok(result);
        }

        /// <summary>
        /// Obtener estadísticas de una evaluación de dirección específica
        /// </summary>
        [HttpGet("GetEvaluationStatistics/{assessDirectionId}")]
        public async Task<ActionResult<ResponseContract<List<DirectionAthleteStatisticsDto>>>> GetEvaluationStatistics(
            Guid assessDirectionId)
        {
            if (!(await _access.CanViewEvaluationAsync(User, EvaluationKind.Direction, assessDirectionId, HttpContext.RequestAborted))) return this.Denied<List<DirectionAthleteStatisticsDto>>();
            var result = await _assessDirectionService.GetEvaluationStatistics(assessDirectionId);
            // Quien salió del equipo ya no aparece en sus resultados (la evaluación sigue siendo suya).
            var hidden = await _access.HiddenAthletesAsync(User, EvaluationKind.Direction, assessDirectionId, HttpContext.RequestAborted);
            result.Data?.RemoveAll(x => hidden.Contains(x.AthleteId));
            return Ok(result);
        }

        /// <summary>
        /// Obtener los detalles completos de una evaluación de dirección específica
        /// </summary>
        [HttpGet("GetEvaluationDetails/{assessDirectionId}")]
        public async Task<ActionResult<ResponseContract<DirectionEvaluationDetailsDto>>> GetEvaluationDetails(
            Guid assessDirectionId)
        {
            if (!(await _access.CanViewEvaluationAsync(User, EvaluationKind.Direction, assessDirectionId, HttpContext.RequestAborted))) return this.Denied<DirectionEvaluationDetailsDto>();
            var result = await _assessDirectionService.GetEvaluationDetails(assessDirectionId);
            var hidden = await _access.HiddenAthletesAsync(User, EvaluationKind.Direction, assessDirectionId, HttpContext.RequestAborted);
            if (result.Data is { } d && hidden.Count > 0)
            {
                d.Athletes?.RemoveAll(x => hidden.Contains(x.AthleteId));
                d.Throws?.RemoveAll(x => hidden.Contains(x.AthleteId));
                d.Statistics?.RemoveAll(x => hidden.Contains(x.AthleteId));
            }
            return Ok(result);
        }

        /// <summary>
        /// Verifica si un entrenador ya ha generado alguna evaluación de control de dirección
        /// </summary>
        /// <param name="coachId">ID del entrenador a consultar</param>
        /// <returns>Indica si tiene evaluaciones y el total generado</returns>
        [HttpGet("CoachHasEvaluations/{coachId}")]
        public async Task<ActionResult<ResponseContract<CoachHasDirectionEvaluationsDto>>> CoachHasEvaluations(Guid coachId)
        {
            if (!(_access.IsSelfOrAdmin(User, coachId))) return this.Denied<CoachHasDirectionEvaluationsDto>();
            var result = await _assessDirectionService.CoachHasEvaluations(coachId);
            return Ok(result);
        }
    }
}

