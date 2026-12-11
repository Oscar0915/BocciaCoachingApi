using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.MicrocycleType;
using BocciaCoaching.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class MicrocycleTypeController : ControllerBase
    {
        private readonly IMicrocycleTypeService _service;
        private readonly IAccessGuard _access;

        public MicrocycleTypeController(IMicrocycleTypeService service, IAccessGuard access)
        {
            _service = service;
            _access = access;
        }

        /// <summary>Crear un nuevo tipo de microciclo (administrador)</summary>
        [HttpPost("Create")]
        public async Task<ActionResult<ResponseContract<MicrocycleTypeResponseDto>>> Create(CreateMicrocycleTypeDto dto)
        {
            if (!(User.IsAdmin())) return this.Denied<MicrocycleTypeResponseDto>();
            var result = await _service.Create(dto);
            return Ok(result);
        }

        /// <summary>Obtener todos los tipos de microciclo (valores por defecto)</summary>
        [HttpGet("GetAll")]
        public async Task<ActionResult<ResponseContract<List<MicrocycleTypeResponseDto>>>> GetAll()
        {
            var result = await _service.GetAll();
            return Ok(result);
        }

        /// <summary>Obtener un tipo de microciclo por Id (valores por defecto)</summary>
        [HttpGet("GetById/{id}")]
        public async Task<ActionResult<ResponseContract<MicrocycleTypeResponseDto>>> GetById(Guid id)
        {
            var result = await _service.GetById(id);
            return Ok(result);
        }

        /// <summary>Obtener todos los tipos con los porcentajes personalizados del coach</summary>
        [HttpGet("GetAllForCoach/{coachId}")]
        public async Task<ActionResult<ResponseContract<List<MicrocycleTypeResponseDto>>>> GetAllForCoach(Guid coachId)
        {
            if (!(_access.IsSelfOrAdmin(User, coachId))) return this.Denied<List<MicrocycleTypeResponseDto>>();
            var result = await _service.GetAllForCoach(coachId);
            return Ok(result);
        }

        /// <summary>Obtener un tipo de microciclo con los porcentajes del coach</summary>
        [HttpGet("GetForCoach/{id}/{coachId}")]
        public async Task<ActionResult<ResponseContract<MicrocycleTypeResponseDto>>> GetForCoach(Guid id, Guid coachId)
        {
            if (!(_access.IsSelfOrAdmin(User, coachId))) return this.Denied<MicrocycleTypeResponseDto>();
            var result = await _service.GetByIdForCoach(id, coachId);
            return Ok(result);
        }

        /// <summary>Actualizar los porcentajes personalizados de un coach</summary>
        [HttpPut("UpdateCoachPercentages")]
        public async Task<ActionResult<ResponseContract<bool>>> UpdateCoachPercentages(UpdateCoachPercentagesDto dto)
        {
            if (!(_access.IsSelfOrAdmin(User, dto.CoachId))) return this.Denied<bool>();
            var result = await _service.UpdateCoachPercentages(dto);
            return Ok(result);
        }

        /// <summary>Restablecer los porcentajes de un coach a los valores por defecto</summary>
        [HttpDelete("ResetCoachPercentages/{coachId}/{microcycleTypeId}")]
        public async Task<ActionResult<ResponseContract<bool>>> ResetCoachPercentages(Guid coachId, Guid microcycleTypeId)
        {
            if (!(_access.IsSelfOrAdmin(User, coachId))) return this.Denied<bool>();
            var result = await _service.ResetCoachPercentages(coachId, microcycleTypeId);
            return Ok(result);
        }

        /// <summary>
        /// Obtener los tipos de microciclo configurados (catálogo) y los tipos de microciclos
        /// que están construidos en macrociclos de la aplicación, con su cantidad de uso.
        /// </summary>
        [HttpGet("GetOverview")]
        public async Task<ActionResult<ResponseContract<MicrocycleTypesOverviewDto>>> GetOverview()
        {
            var result = await _service.GetOverview();
            return Ok(result);
        }

        /// <summary>Insertar un nuevo día por defecto para un tipo de microciclo</summary>
        [HttpPost("CreateDayDefault")]
        public async Task<ActionResult<ResponseContract<MicrocycleTypeDayDefaultResponseDto>>> CreateDayDefault(CreateMicrocycleTypeDayDefaultDto dto)
        {
            if (!(User.IsAdmin())) return this.Denied<MicrocycleTypeDayDefaultResponseDto>();
            var result = await _service.CreateDayDefault(dto);
            return Ok(result);
        }

        // ─── Distribución de componentes personalizada por coach ─────────────────

        /// <summary>
        /// Guardar (crear o actualizar) la distribución de componentes de entrenamiento
        /// personalizada del coach para un tipo de microciclo.
        /// Los valores (FísicaGeneral, FísicaEspecial, Técnica, Táctica, Teórica, Psicológica)
        /// deben sumar 1.0. Solo afecta a ese coach específico.
        /// </summary>
        [HttpPut("UpsertCoachDistribution")]
        public async Task<ActionResult<ResponseContract<CoachMicrocycleTypeDistributionDto>>> UpsertCoachDistribution(
            UpsertCoachMicrocycleTypeDistributionDto dto)
        {
            if (!(_access.IsSelfOrAdmin(User, dto.CoachId))) return this.Denied<CoachMicrocycleTypeDistributionDto>();
            var result = await _service.UpsertCoachDistribution(dto);
            return Ok(result);
        }

        /// <summary>
        /// Obtener la distribución personalizada del coach para un tipo de microciclo.
        /// Si no tiene personalización devuelve null (se usan los valores por defecto del sistema).
        /// </summary>
        [HttpGet("GetCoachDistribution/{coachId}/{microcycleTypeId}")]
        public async Task<ActionResult<ResponseContract<CoachMicrocycleTypeDistributionDto?>>> GetCoachDistribution(
            Guid coachId, Guid microcycleTypeId)
        {
            if (!(_access.IsSelfOrAdmin(User, coachId))) return this.Denied<CoachMicrocycleTypeDistributionDto?>();
            var result = await _service.GetCoachDistribution(coachId, microcycleTypeId);
            return Ok(result);
        }

        /// <summary>
        /// Obtener todas las distribuciones personalizadas de un coach
        /// (una por cada tipo de microciclo que haya configurado).
        /// </summary>
        [HttpGet("GetAllCoachDistributions/{coachId}")]
        public async Task<ActionResult<ResponseContract<List<CoachMicrocycleTypeDistributionDto>>>> GetAllCoachDistributions(Guid coachId)
        {
            if (!(_access.IsSelfOrAdmin(User, coachId))) return this.Denied<List<CoachMicrocycleTypeDistributionDto>>();
            var result = await _service.GetAllCoachDistributions(coachId);
            return Ok(result);
        }

        /// <summary>
        /// Eliminar la distribución personalizada del coach para un tipo de microciclo.
        /// Los nuevos macrociclos de ese coach usarán los valores por defecto del sistema.
        /// </summary>
        [HttpDelete("DeleteCoachDistribution/{coachId}/{microcycleTypeId}")]
        public async Task<ActionResult<ResponseContract<bool>>> DeleteCoachDistribution(Guid coachId, Guid microcycleTypeId)
        {
            if (!(_access.IsSelfOrAdmin(User, coachId))) return this.Denied<bool>();
            var result = await _service.DeleteCoachDistribution(coachId, microcycleTypeId);
            return Ok(result);
        }
    }
}

