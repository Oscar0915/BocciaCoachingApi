﻿using Microsoft.AspNetCore.Authorization;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.AssessStrength;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Statistic;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Interfaces;
using BocciaCoaching.Models.DTO.AssessStrength;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AssessStrengthController: ControllerBase
    {

        private readonly IAssessStrengthService _assessStrengthService;
        private readonly IAccessGuard _access;

        public AssessStrengthController(IAssessStrengthService assessStrengthService, IAccessGuard access) { 
        _assessStrengthService = assessStrengthService;
        _access = access;
        }



        [Microsoft.AspNetCore.Authorization.Authorize(Roles = BocciaCoaching.Infrastructure.Auth.AuthRoles.Coach + "," + BocciaCoaching.Infrastructure.Auth.AuthRoles.Admin)] // ES: solo el entrenador crea evaluaciones
        [HttpPost("AddEvaluation")]
        public async Task<ActionResult<ResponseContract<ResponseAddAssessStrengthDto>>> NewEvaluation(AddAssessStrengthDto user)
        {
            if (!(await _access.CanManageTeamAsync(User, user.TeamId, HttpContext.RequestAborted) && _access.IsSelfOrAdmin(User, user.CoachId))) return this.Denied<ResponseAddAssessStrengthDto>();
            var result = await _assessStrengthService.CreateEvaluation(user);
            return Ok(result);
        }


        /// <summary>
        /// ES: Carga una evaluación de fuerza hecha a mano (planilla de Excel) al histórico del atleta.
        /// </summary>
        [Microsoft.AspNetCore.Authorization.Authorize(Roles = BocciaCoaching.Infrastructure.Auth.AuthRoles.Coach + "," + BocciaCoaching.Infrastructure.Auth.AuthRoles.Admin)]
        [HttpPost("Import")]
        public async Task<ActionResult<ResponseContract<ImportStrengthResultDto>>> ImportEvaluation(ImportStrengthEvaluationDto dto)
        {
            if (!await _access.CanManageTeamAsync(User, dto.TeamId, HttpContext.RequestAborted)) return this.Denied<ImportStrengthResultDto>();
            var result = await _assessStrengthService.ImportEvaluation(dto, User.GetUserId());
            return Ok(result);
        }


        [HttpPost("AthletesToEvaluated")]
        public async Task<ActionResult<IEnumerable<ResponseContract<AthletesToEvaluated>>>> AthletesToEvaluated(RequestAddAthleteToEvaluationDto user)
        {
            if (!(await _access.CanManageEvaluationAsync(User, EvaluationKind.Strength, user.AssessStrengthId, HttpContext.RequestAborted))) return this.Denied<AthletesToEvaluated>();
            var users = await _assessStrengthService.AgregarAtletaAEvaluacion(user);
            return Ok(users);
        }


        /// <summary>
        /// Agregar el detalle de un lanzamiento de la prueba de fuerza
        /// </summary>
        /// <param name="user"></param>
        /// <returns></returns>
        [HttpPost("AddDeatilsToEvaluation")]
        public async Task<ActionResult<IEnumerable<bool>>> AddDeatilsToEvaluation(RequestAddDetailToEvaluationForAthlete user)
        {
            if (!(await _access.CanManageEvaluationAsync(User, EvaluationKind.Strength, user.AssessStrengthId, HttpContext.RequestAborted))) return this.Denied<bool>();
            var users = await _assessStrengthService.AgregarDetalleDeEvaluacion(user);
            return Ok(users);
        }

        /// <summary>
        /// Valida si hay una evaluación de fuerza activa y devuelve toda la información de la evaluación con todos los lanzamientos
        /// </summary>
        /// <param name="teamId">ID del equipo para buscar evaluación activa</param>
        /// <param name="coachId">ID del entrenador para buscar evaluación activa</param>
        /// <returns>Información completa de la evaluación activa o null si no hay ninguna</returns>
        [HttpGet("GetActiveEvaluation/{teamId}/{coachId}")]
        public async Task<ActionResult<ResponseContract<ActiveEvaluationDto>>> GetActiveEvaluation(Guid teamId, Guid coachId)
        {
            if (!(await _access.CanViewTeamAsync(User, teamId, HttpContext.RequestAborted))) return this.Denied<ActiveEvaluationDto>();
            var result = await _assessStrengthService.GetActiveEvaluationWithDetails(teamId, coachId);
            return Ok(result);
        }

        /// <summary>
        /// Endpoint de debugging para verificar qué datos hay en las tablas relacionadas con evaluaciones
        /// </summary>
        /// <param name="teamId">ID del equipo</param>
        /// <returns>Información de debugging sobre las evaluaciones del equipo</returns>
        [Authorize(Roles = AuthRoles.Admin)]
        [HttpGet("DebugEvaluations/{teamId}")]
        public async Task<ActionResult> DebugEvaluations(Guid teamId)
        {
            var debugInfo = await _assessStrengthService.GetEvaluationDebugInfo(teamId);
            return Ok(debugInfo);
        }

        /// <summary>
        /// Actualizar el estado de una evaluación (A=Activa, T=Terminada, C=Cancelada)
        /// </summary>
        /// <param name="updateDto">Datos para actualizar el estado</param>
        /// <returns>Resultado de la operación</returns>
        [HttpPut("UpdateState")]
        public async Task<ActionResult<ResponseContract<bool>>> UpdateEvaluationState(UpdateAssessStregthDto updateDto)
        {
            if (!(await _access.CanManageEvaluationAsync(User, EvaluationKind.Strength, updateDto.Id, HttpContext.RequestAborted))) return this.Denied<bool>();
            var result = await _assessStrengthService.UpdateEvaluationState(updateDto);
            return Ok(result);
        }

        /// <summary>
        /// Cancela una evaluación de fuerza (sólo el coach creador puede cancelar)
        /// </summary>
        [HttpPost("Cancel")]
        public async Task<ActionResult<ResponseContract<bool>>> CancelEvaluation(CancelAssessStrengthDto cancelDto)
        {
            if (!(await _access.CanManageEvaluationAsync(User, EvaluationKind.Strength, cancelDto.AssessStrengthId, HttpContext.RequestAborted))) return this.Denied<bool>();
            var result = await _assessStrengthService.CancelEvaluation(cancelDto);
            return Ok(result);
        }

        /// <summary>
        /// Obtener todas las evaluaciones de un equipo (activas e históricas)
        /// </summary>
        /// <param name="teamId">ID del equipo</param>
        /// <returns>Lista de evaluaciones del equipo</returns>
        [HttpGet("GetTeamEvaluations/{teamId}")]
        public async Task<ActionResult<ResponseContract<List<EvaluationSummaryDto>>>> GetTeamEvaluations(Guid teamId)
        {
            if (!(await _access.CanViewTeamAsync(User, teamId, HttpContext.RequestAborted))) return this.Denied<List<EvaluationSummaryDto>>();
            var result = await _assessStrengthService.GetTeamEvaluations(teamId);
            return Ok(result);
        }

        /// <summary>
        /// Obtener estadísticas de una evaluación específica
        /// </summary>
        /// <param name="assessStrengthId">ID de la evaluación</param>
        /// <returns>Estadísticas de la evaluación</returns>
        [HttpGet("GetEvaluationStatistics/{assessStrengthId}")]
        public async Task<ActionResult<ResponseContract<List<AthleteStatisticsDto>>>> GetEvaluationStatistics(Guid assessStrengthId)
        {
            if (!(await _access.CanViewEvaluationAsync(User, EvaluationKind.Strength, assessStrengthId, HttpContext.RequestAborted))) return this.Denied<List<AthleteStatisticsDto>>();
            var result = await _assessStrengthService.GetEvaluationStatistics(assessStrengthId);
            // Quien salió del equipo ya no aparece en sus resultados (la evaluación sigue siendo suya).
            var hidden = await _access.HiddenAthletesAsync(User, EvaluationKind.Strength, assessStrengthId, HttpContext.RequestAborted);
            result.Data?.RemoveAll(x => hidden.Contains(x.AthleteId));
            return Ok(result);
        }

        /// <summary>
        /// Obtener los detalles completos de una evaluación específica
        /// </summary>
        /// <param name="assessStrengthId">ID de la evaluación</param>
        /// <returns>Detalles completos de la evaluación</returns>
        [HttpGet("GetEvaluationDetails/{assessStrengthId}")]
        public async Task<ActionResult<ResponseContract<EvaluationDetailsDto>>> GetEvaluationDetails(Guid assessStrengthId)
        {
            if (!(await _access.CanViewEvaluationAsync(User, EvaluationKind.Strength, assessStrengthId, HttpContext.RequestAborted))) return this.Denied<EvaluationDetailsDto>();
            var result = await _assessStrengthService.GetEvaluationDetails(assessStrengthId);
            var hidden = await _access.HiddenAthletesAsync(User, EvaluationKind.Strength, assessStrengthId, HttpContext.RequestAborted);
            if (result.Data is { } d && hidden.Count > 0)
            {
                d.Athletes?.RemoveAll(x => hidden.Contains(x.AthleteId));
                d.Throws?.RemoveAll(x => hidden.Contains(x.AthleteId));
                d.Statistics?.RemoveAll(x => hidden.Contains(x.AthleteId));
            }
            return Ok(result);
        }

        /// <summary>
        /// Verifica si un entrenador ya ha generado alguna evaluación de fuerza
        /// </summary>
        /// <param name="coachId">ID del entrenador a consultar</param>
        /// <returns>Indica si tiene evaluaciones y el total generado</returns>
        [HttpGet("CoachHasEvaluations/{coachId}")]
        public async Task<ActionResult<ResponseContract<CoachHasEvaluationsDto>>> CoachHasEvaluations(Guid coachId)
        {
            if (!(_access.IsSelfOrAdmin(User, coachId))) return this.Denied<CoachHasEvaluationsDto>();
            var result = await _assessStrengthService.CoachHasEvaluations(coachId);
            return Ok(result);
        }
    }
}
