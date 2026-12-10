using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Session;
using BocciaCoaching.Services.Interfaces;
using BocciaCoaching.Services.Training;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers
{
    /// <summary>
    /// Sesiones de entrenamiento. Crear, editar y borrar sesiones o ejercicios es solo del
    /// entrenador del macrociclo (o de su equipo) y del administrador: el atleta solo las ve y
    /// registra su ejecución desde el reproductor (api/v1/athlete/training).
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class TrainingSessionController : ControllerBase
    {
        private const string Coaches = AuthRoles.Coach + "," + AuthRoles.Admin;
        private readonly ITrainingSessionService _service;
        private readonly ISessionAccess _access;

        public TrainingSessionController(ITrainingSessionService service, ISessionAccess access)
        {
            _service = service;
            _access = access;
        }

        private ObjectResult Denied<T>(string message = "Solo el entrenador del atleta puede modificar esta sesión.") =>
            StatusCode(StatusCodes.Status403Forbidden, ResponseContract<T>.Forbidden(message));

        /// <summary>El atleta solo puede consultar o mover sus propias sesiones.</summary>
        private bool IsOtherAthlete(Guid athleteId) =>
            !User.IsAdmin() && !User.IsInRole(AuthRoles.Coach) && athleteId != User.GetUserId();

        /// <summary>
        /// Crear una sesión de entrenamiento para un microciclo.
        /// Si no se envían partes, se crean automáticamente las 4 partes predeterminadas
        /// (Propulsion, Saremas, 2x1, Escenarios de juego).
        /// </summary>
        [HttpPost("Create")]
        [Authorize(Roles = Coaches)]
        public async Task<ActionResult<ResponseContract<TrainingSessionResponseDto>>> Create(CreateTrainingSessionDto dto)
        {
            if (!await _access.CanManageMicrocycleAsync(User, dto.MicrocycleId, HttpContext.RequestAborted))
                return Denied<TrainingSessionResponseDto>("Solo el entrenador del atleta puede crear sesiones en esta semana.");
            var result = await _service.CreateSession(dto);
            return Ok(result);
        }

        /// <summary>
        /// Obtener una sesión de entrenamiento por ID con todas sus partes y secciones
        /// </summary>
        [HttpGet("GetById/{sessionId}")]
        public async Task<ActionResult<ResponseContract<TrainingSessionResponseDto>>> GetById(Guid sessionId)
        {
            if (!await _access.CanViewSessionAsync(User, sessionId, HttpContext.RequestAborted))
                return Denied<TrainingSessionResponseDto>("No tienes acceso a esta sesión.");
            var result = await _service.GetById(sessionId);
            return Ok(result);
        }

        /// <summary>
        /// Obtener todas las sesiones de un microciclo (resumen)
        /// </summary>
        [HttpGet("GetByMicrocycle/{microcycleId}")]
        public async Task<ActionResult<ResponseContract<List<TrainingSessionSummaryDto>>>> GetByMicrocycle(Guid microcycleId)
        {
            if (!await _access.CanViewMicrocycleAsync(User, microcycleId, HttpContext.RequestAborted))
                return Denied<List<TrainingSessionSummaryDto>>("No tienes acceso a esta semana.");
            var result = await _service.GetByMicrocycle(microcycleId);
            return Ok(result);
        }

        /// <summary>
        /// Actualizar una sesión de entrenamiento (estado, tiempos, porcentaje, día)
        /// </summary>
        [HttpPut("Update")]
        [Authorize(Roles = Coaches)]
        public async Task<ActionResult<ResponseContract<TrainingSessionResponseDto>>> Update(UpdateTrainingSessionDto dto)
        {
            if (!await _access.CanManageSessionAsync(User, dto.TrainingSessionId, HttpContext.RequestAborted))
                return Denied<TrainingSessionResponseDto>();
            var result = await _service.UpdateSession(dto);
            return Ok(result);
        }

        /// <summary>
        /// Eliminar una sesión de entrenamiento y todas sus partes/secciones
        /// </summary>
        [HttpDelete("Delete/{sessionId}")]
        [Authorize(Roles = Coaches)]
        public async Task<ActionResult<ResponseContract<bool>>> Delete(Guid sessionId)
        {
            if (!await _access.CanManageSessionAsync(User, sessionId, HttpContext.RequestAborted))
                return Denied<bool>();
            var result = await _service.DeleteSession(sessionId);
            return Ok(result);
        }

    

        /// <summary>
        /// Agregar una sección a una parte de la sesión
        /// </summary>
        [HttpPost("AddSection")]
        [Authorize(Roles = Coaches)]
        public async Task<ActionResult<ResponseContract<SessionSectionResponseDto>>> AddSection(AddSessionSectionDto dto)
        {
            if (!await _access.CanManagePartAsync(User, dto.SessionPartId, HttpContext.RequestAborted))
                return Denied<SessionSectionResponseDto>();
            var result = await _service.AddSection(dto);
            return Ok(result);
        }

        /// <summary>
        /// Actualizar una sección individual
        /// </summary>
        [HttpPut("UpdateSection")]
        [Authorize(Roles = Coaches)]
        public async Task<ActionResult<ResponseContract<SessionSectionResponseDto>>> UpdateSection(UpdateSessionSectionDto dto)
        {
            if (!await _access.CanManageSectionAsync(User, dto.SessionSectionId, HttpContext.RequestAborted))
                return Denied<SessionSectionResponseDto>();
            var result = await _service.UpdateSection(dto);
            return Ok(result);
        }

        /// <summary>
        /// Eliminar una sección
        /// </summary>
        [HttpDelete("DeleteSection/{sectionId}")]
        [Authorize(Roles = Coaches)]
        public async Task<ActionResult<ResponseContract<bool>>> DeleteSection(Guid sectionId)
        {
            if (!await _access.CanManageSectionAsync(User, sectionId, HttpContext.RequestAborted))
                return Denied<bool>();
            var result = await _service.DeleteSection(sectionId);
            return Ok(result);
        }

        // ===================== ATHLETE ENDPOINTS =====================

        /// <summary>
        /// Obtener las sesiones de entrenamiento asignadas a un atleta en un rango de fechas.
        /// Busca a través de la relación Macrocycle (AthleteId) → Microcycle (StartDate/EndDate) → TrainingSession.
        /// </summary>
        [HttpPost("Athlete/GetSessionsByDateRange")]
        public async Task<ActionResult<ResponseContract<List<AthleteSessionSummaryDto>>>> GetSessionsByAthleteInDateRange(GetAthleteSessionsDto dto)
        {
            if (IsOtherAthlete(dto.AthleteId)) return Denied<List<AthleteSessionSummaryDto>>("Solo puedes ver tus sesiones.");
            var result = await _service.GetSessionsByAthleteInDateRange(dto);
            return Ok(result);
        }

        /// <summary>
        /// Obtener el detalle completo de una sesión con todas sus partes y secciones para un atleta.
        /// Valida que la sesión pertenezca al atleta.
        /// </summary>
        [HttpGet("Athlete/GetSessionDetail/{sessionId}/{athleteId}")]
        public async Task<ActionResult<ResponseContract<TrainingSessionResponseDto>>> GetSessionDetailForAthlete(Guid sessionId, Guid athleteId)
        {
            if (IsOtherAthlete(athleteId)) return Denied<TrainingSessionResponseDto>("Solo puedes ver tus sesiones.");
            var result = await _service.GetSessionDetailForAthlete(sessionId, athleteId);
            return Ok(result);
        }

        /// <summary>
        /// Iniciar una sesión de entrenamiento (cambia estado de 'programada' a 'en_proceso' y registra la hora de inicio).
        /// Solo el atleta asignado puede iniciar la sesión.
        /// </summary>
        [HttpPut("Athlete/StartSession")]
        public async Task<ActionResult<ResponseContract<TrainingSessionResponseDto>>> StartSession(AthleteUpdateSessionStatusDto dto)
        {
            if (dto.AthleteId != User.GetUserId()) return Denied<TrainingSessionResponseDto>("Solo el atleta puede iniciar su sesión.");
            var result = await _service.StartSession(dto);
            return Ok(result);
        }

        /// <summary>
        /// Finalizar una sesión de entrenamiento (cambia estado de 'en_proceso' a 'finalizada' y registra la hora de fin).
        /// Solo el atleta asignado puede finalizar la sesión.
        /// </summary>
        [HttpPut("Athlete/FinishSession")]
        public async Task<ActionResult<ResponseContract<TrainingSessionResponseDto>>> FinishSession(AthleteUpdateSessionStatusDto dto)
        {
            if (dto.AthleteId != User.GetUserId()) return Denied<TrainingSessionResponseDto>("Solo el atleta puede terminar su sesión.");
            var result = await _service.FinishSession(dto);
            return Ok(result);
        }
    }
}

