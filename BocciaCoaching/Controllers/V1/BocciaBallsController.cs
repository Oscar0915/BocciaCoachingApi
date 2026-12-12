using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Training;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: Bocias del atleta autenticado (todas las categorías): ficha de cada bola (marca, modelo, dureza,
    /// peso, cubierta), el juego con el que compite y su rendimiento con cada cambio de bolas. En BC3,
    /// además, registra sus mediciones de
    /// calibración (altura en la rampa → distancia en la cancha) y elige las 6 por color con las que
    /// va a jugar. Con las mediciones se estima a qué altura soltar cada bola para cada distancia.
    /// </summary>
    [Route("api/v1/me/boccia-balls")]
    [Tags("Boccias del atleta")]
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

        /// <summary>Rendimiento en evaluaciones con cada juego de bolas (periodos entre cambios y avisos).</summary>
        [HttpGet("performance")]
        public async Task<ActionResult<ResponseContract<BallPerformanceDto>>> Performance(CancellationToken ct)
            => FromResult(await service.PerformanceAsync(User.GetUserId(), ct));

        /// <summary>Corrige una medición (altura, distancia, piso o "Bola fuera") sin borrarla.</summary>
        [HttpPut("points/{pointId:guid}")]
        public async Task<ActionResult<ResponseContract<BocciaBallDto>>> UpdatePoint(
            Guid pointId, AddBallPointDto dto, CancellationToken ct)
            => FromResult(await service.UpdatePointAsync(User.GetUserId(), pointId, dto, ct));

        [HttpDelete("points/{pointId:guid}")]
        public async Task<ActionResult<ResponseContract<BocciaBallDto>>> DeletePoint(Guid pointId, CancellationToken ct)
            => FromResult(await service.DeletePointAsync(User.GetUserId(), pointId, ct));
    }

    /// <summary>ES: Calibración de boccias de un atleta, vista por su entrenador (solo lectura).</summary>
    [Route("api/v1/coach/athletes/{athleteId:guid}/boccia-balls")]
    [Tags("Boccias del atleta")]
    [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin)]
    public sealed class CoachBocciaBallsController(IBocciaBallService service) : ApiControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<ResponseContract<List<BocciaBallDto>>>> List(Guid athleteId, CancellationToken ct)
            => FromResult(await service.ListForCoachAsync(User.GetUserId(), athleteId, ct));

        [HttpGet("performance")]
        public async Task<ActionResult<ResponseContract<BallPerformanceDto>>> Performance(Guid athleteId, CancellationToken ct)
            => FromResult(await service.PerformanceForCoachAsync(User.GetUserId(), athleteId, ct));
    }
}
