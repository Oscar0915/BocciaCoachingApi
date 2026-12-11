using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Planning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1.Admin
{
    /// <summary>
    /// ES: Banco Modelo COA (back office): el administrador edita los ejercicios base del método
    /// (objetivo, descripción, valores por defecto, montaje y jugada). Lo que guarda lo ven todos
    /// los entrenadores en el banco y los atletas en las tandas de ese ejercicio.
    /// </summary>
    [Route("api/v1/admin/coa-exercises")]
    [Tags("Back office · Banco Modelo COA")]
    [Authorize(Roles = AuthRoles.Admin)]
    public sealed class AdminCoaExercisesController(IExerciseBankService service, IPlayDraftService drafts) : ApiControllerBase
    {
        /// <summary>Ejercicios base con lo que se ha editado.</summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<List<BankExerciseDto>>>> List(CancellationToken ct)
            => FromResult(await service.ListBaseAsync(ct));

        /// <summary>Guarda la versión editada de un ejercicio base (componente y código del catálogo).</summary>
        [HttpPut("{componentKey}/{code}")]
        public async Task<ActionResult<ResponseContract<BankExerciseDto>>> Save(
            string componentKey, string code, SaveBankExerciseDto dto, CancellationToken ct)
            => FromResult(await service.SaveBaseAsync(User.GetUserId(), componentKey, code, dto, ct));

        /// <summary>Vuelve el ejercicio a la versión original del Modelo COA.</summary>
        [HttpDelete("{componentKey}/{code}")]
        public async Task<ActionResult<ResponseContract<BankExerciseDto>>> Reset(string componentKey, string code, CancellationToken ct)
            => FromResult(await service.ResetBaseAsync(componentKey, code, ct));

        /// <summary>Borrador de la jugada a partir de la descripción (IA).</summary>
        [HttpPost("play-draft")]
        [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting(AuthenticationSetup.AiRateLimitPolicy)]
        public async Task<ActionResult<ResponseContract<PlayDraftDto>>> PlayDraft(PlayDraftRequestDto dto, CancellationToken ct)
            => FromResult(await drafts.DraftAsync(dto, ct));
    }
}
