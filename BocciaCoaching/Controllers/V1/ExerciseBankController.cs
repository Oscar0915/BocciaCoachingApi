using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Planning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: Banco de ejercicios: los del Modelo COA más los que crean los entrenadores (privados,
    /// del equipo o para todos). Desde el planificador se agregan a un día.
    /// </summary>
    [Route("api/v1/exercise-bank")]
    [Tags("Planificación")]
    [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin)]
    public sealed class ExerciseBankController(IExerciseBankService service, IPlayDraftService drafts) : ApiControllerBase
    {
        private bool IsAdmin => User.IsInRole(AuthRoles.Admin);

        [HttpGet]
        public async Task<ActionResult<ResponseContract<List<BankExerciseDto>>>> List(CancellationToken ct)
            => FromResult(await service.ListAsync(User.GetUserId(), ct));

        /// <summary>Borrador de la jugada a partir de la descripción (IA). El entrenador lo corrige en la cancha.</summary>
        [HttpPost("play-draft")]
        [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting(AuthenticationSetup.AiRateLimitPolicy)]
        public async Task<ActionResult<ResponseContract<PlayDraftDto>>> PlayDraft(PlayDraftRequestDto dto, CancellationToken ct)
            => FromResult(await drafts.DraftAsync(dto, ct));

        [HttpPost]
        public async Task<ActionResult<ResponseContract<BankExerciseDto>>> Create(SaveBankExerciseDto dto, CancellationToken ct)
            => FromResult(await service.CreateAsync(User.GetUserId(), dto, ct));

        [HttpPut("{id:guid}")]
        public async Task<ActionResult<ResponseContract<BankExerciseDto>>> Update(Guid id, SaveBankExerciseDto dto, CancellationToken ct)
            => FromResult(await service.UpdateAsync(User.GetUserId(), IsAdmin, id, dto, ct));

        /// <summary>Bloques del banco: los del Modelo COA y los propios del entrenador (solo él los ve).</summary>
        [HttpGet("blocks")]
        public async Task<ActionResult<ResponseContract<List<BankBlockDto>>>> Blocks(CancellationToken ct)
            => FromResult(await service.BlocksAsync(User.GetUserId(), ct));

        [HttpPost("blocks")]
        public async Task<ActionResult<ResponseContract<BankBlockDto>>> CreateBlock(SaveBankBlockDto dto, CancellationToken ct)
            => FromResult(await service.CreateBlockAsync(User.GetUserId(), dto, ct));

        [HttpPut("blocks/{blockId:guid}")]
        public async Task<ActionResult<ResponseContract<BankBlockDto>>> RenameBlock(Guid blockId, SaveBankBlockDto dto, CancellationToken ct)
            => FromResult(await service.RenameBlockAsync(User.GetUserId(), blockId, dto, ct));

        /// <summary>Borra un bloque propio sin ejercicios.</summary>
        [HttpDelete("blocks/{blockId:guid}")]
        public async Task<ActionResult<ResponseContract<bool>>> DeleteBlock(Guid blockId, CancellationToken ct)
            => FromResult(await service.DeleteBlockAsync(User.GetUserId(), blockId, ct));

        /// <summary>Cambia un ejercicio propio de bloque (tablero del banco).</summary>
        [HttpPut("{id:guid}/block")]
        public async Task<ActionResult<ResponseContract<BankExerciseDto>>> Move(Guid id, MoveBankExerciseDto dto, CancellationToken ct)
            => FromResult(await service.MoveAsync(User.GetUserId(), IsAdmin, id, dto, ct));

        [HttpDelete("{id:guid}")]
        public async Task<ActionResult<ResponseContract<bool>>> Delete(Guid id, CancellationToken ct)
            => FromResult(await service.DeleteAsync(User.GetUserId(), IsAdmin, id, ct));
    }
}
