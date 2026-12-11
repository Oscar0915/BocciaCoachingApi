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

        [HttpDelete("{id:guid}")]
        public async Task<ActionResult<ResponseContract<bool>>> Delete(Guid id, CancellationToken ct)
            => FromResult(await service.DeleteAsync(User.GetUserId(), IsAdmin, id, ct));
    }
}
