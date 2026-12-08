using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Training;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: Bocias del atleta autenticado (BC3): registra cada bola (color, apodo), sus mediciones de
    /// calibración (altura en la rampa → distancia en la cancha) y elige las 6 por color con las que
    /// va a jugar. Con las mediciones se estima a qué altura soltar cada bola para cada distancia.
    /// </summary>
    [Route("api/v1/me/boccia-balls")]
    [Tags("Calibración de boccias (BC3)")]
    [Authorize]
    public sealed class BocciaBallsController(IBocciaBallService service) : ApiControllerBase
    {
        /// <summary>Todas las bolas del atleta con sus mediciones y las alturas estimadas (1,5 a 10 m).</summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<List<BocciaBallDto>>>> List(CancellationToken ct)
            => FromResult(await service.ListAsync(User.GetUserId(), ct));

        /// <summary>Registra una bola (color roja o azul, nombre o apodo y notas).</summary>
        [HttpPost]
        public async Task<ActionResult<ResponseContract<BocciaBallDto>>> Create(SaveBocciaBallDto dto, CancellationToken ct)
            => FromResult(await service.SaveAsync(User.GetUserId(), null, dto, ct));

        [HttpPut("{ballId:guid}")]
        public async Task<ActionResult<ResponseContract<BocciaBallDto>>> Update(Guid ballId, SaveBocciaBallDto dto, CancellationToken ct)
            => FromResult(await service.SaveAsync(User.GetUserId(), ballId, dto, ct));

        [HttpDelete("{ballId:guid}")]
        public async Task<ActionResult<ResponseContract<bool>>> Delete(Guid ballId, CancellationToken ct)
            => FromResult(await service.DeleteAsync(User.GetUserId(), ballId, ct));

        /// <summary>Elige o quita la bola del juego (máximo 6 por color).</summary>
        [HttpPut("{ballId:guid}/selected")]
        public async Task<ActionResult<ResponseContract<BocciaBallDto>>> SetSelected(
            Guid ballId, SetBallSelectedDto dto, CancellationToken ct)
            => FromResult(await service.SetSelectedAsync(User.GetUserId(), ballId, dto.Selected, ct));

        /// <summary>Agrega una medición: soltada a esa altura (cm) llegó a esa distancia (m).</summary>
        [HttpPost("{ballId:guid}/points")]
        public async Task<ActionResult<ResponseContract<BocciaBallDto>>> AddPoint(
            Guid ballId, AddBallPointDto dto, CancellationToken ct)
            => FromResult(await service.AddPointAsync(User.GetUserId(), ballId, dto, ct));

        [HttpDelete("points/{pointId:guid}")]
        public async Task<ActionResult<ResponseContract<BocciaBallDto>>> DeletePoint(Guid pointId, CancellationToken ct)
            => FromResult(await service.DeletePointAsync(User.GetUserId(), pointId, ct));
    }

    /// <summary>ES: Calibración de boccias de un atleta, vista por su entrenador (solo lectura).</summary>
    [Route("api/v1/coach/athletes/{athleteId:guid}/boccia-balls")]
    [Tags("Calibración de boccias (BC3)")]
    [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin)]
    public sealed class CoachBocciaBallsController(IBocciaBallService service) : ApiControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<ResponseContract<List<BocciaBallDto>>>> List(Guid athleteId, CancellationToken ct)
            => FromResult(await service.ListForCoachAsync(User.GetUserId(), athleteId, ct));
    }
}
