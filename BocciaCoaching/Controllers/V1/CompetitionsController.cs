using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Competitions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>ES: Competencias (torneos) del entrenador o de la entidad: convocatoria y resultados.</summary>
    [ApiController]
    [Route("api/v1/competitions")]
    [Authorize]
    [Produces("application/json")]
    public sealed class CompetitionsController(ICompetitionService service) : ApiControllerBase
    {
        /// <summary>Mis competencias (sin orgId: las del entrenador; con orgId: las de la entidad).</summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<List<CompetitionDto>>>> List([FromQuery] Guid? orgId, CancellationToken ct)
            => FromResult(await service.ListAsync(User.GetUserId(), orgId, ct));

        /// <summary>Competencias programadas a las que está convocado un atleta (para su macrociclo).</summary>
        [HttpGet("athletes/{athleteId:guid}/convocations")]
        public async Task<ActionResult<ResponseContract<List<CompetitionDto>>>> Convocations(Guid athleteId, [FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
            => FromResult(await service.AthleteConvocationsAsync(User.GetUserId(), athleteId, from, to, ct));

        [HttpPost]
        public async Task<ActionResult<ResponseContract<CompetitionDto>>> Create(SaveCompetitionDto dto, CancellationToken ct)
            => FromResult(await service.SaveAsync(User.GetUserId(), null, dto, ct));

        [HttpPut("{id:guid}")]
        public async Task<ActionResult<ResponseContract<CompetitionDto>>> Update(Guid id, SaveCompetitionDto dto, CancellationToken ct)
            => FromResult(await service.SaveAsync(User.GetUserId(), id, dto, ct));

        /// <summary>Cancela la competencia y avisa a los convocados.</summary>
        [HttpPost("{id:guid}/cancel")]
        public async Task<ActionResult<ResponseContract<CompetitionDto>>> Cancel(Guid id, CancellationToken ct)
            => FromResult(await service.CancelAsync(User.GetUserId(), id, ct));

        /// <summary>Convoca atletas: a cada uno le llega la notificación con push.</summary>
        [HttpPost("{id:guid}/athletes")]
        public async Task<ActionResult<ResponseContract<CompetitionDto>>> Convoke(Guid id, ConvokeAthletesDto dto, CancellationToken ct)
            => FromResult(await service.ConvokeAsync(User.GetUserId(), id, dto, ct));

        [HttpDelete("{id:guid}/athletes/{athleteId:guid}")]
        public async Task<ActionResult<ResponseContract<CompetitionDto>>> RemoveAthlete(Guid id, Guid athleteId, CancellationToken ct)
            => FromResult(await service.RemoveAthleteAsync(User.GetUserId(), id, athleteId, ct));

        /// <summary>Registra los resultados: alimentan el palmarés de cada atleta y marcan la competencia como realizada.</summary>
        [HttpPost("{id:guid}/results")]
        public async Task<ActionResult<ResponseContract<CompetitionDto>>> Results(Guid id, SaveCompetitionResultsDto dto, CancellationToken ct)
            => FromResult(await service.SaveResultsAsync(User.GetUserId(), id, dto, ct));

        /// <summary>Participantes por categoría con sus puestos (quien la gestiona, y los convocados al terminar).</summary>
        [HttpGet("{id:guid}/board")]
        public async Task<ActionResult<ResponseContract<CompetitionBoardDto>>> Board(Guid id, CancellationToken ct)
            => FromResult(await service.BoardAsync(User.GetUserId(), id, ct));

        /// <summary>Personas registradas que coinciden con lo que se escribe (solo nombre, categoría y delegación).</summary>
        [HttpGet("{id:guid}/participant-suggestions")]
        public async Task<ActionResult<ResponseContract<List<ParticipantSuggestionDto>>>> Suggestions(Guid id, [FromQuery] string? q, [FromQuery(Name = "event")] string? eventKey, CancellationToken ct)
            => FromResult(await service.SuggestParticipantsAsync(User.GetUserId(), id, q, eventKey, ct));

        [HttpPost("{id:guid}/entries")]
        public async Task<ActionResult<ResponseContract<CompetitionBoardDto>>> AddEntry(Guid id, SaveCompetitionEntryDto dto, CancellationToken ct)
            => FromResult(await service.SaveEntryAsync(User.GetUserId(), id, null, dto, ct));

        [HttpPut("{id:guid}/entries/{entryId:guid}")]
        public async Task<ActionResult<ResponseContract<CompetitionBoardDto>>> UpdateEntry(Guid id, Guid entryId, SaveCompetitionEntryDto dto, CancellationToken ct)
            => FromResult(await service.SaveEntryAsync(User.GetUserId(), id, entryId, dto, ct));

        [HttpDelete("{id:guid}/entries/{entryId:guid}")]
        public async Task<ActionResult<ResponseContract<CompetitionBoardDto>>> RemoveEntry(Guid id, Guid entryId, CancellationToken ct)
            => FromResult(await service.RemoveEntryAsync(User.GetUserId(), id, entryId, ct));

        /// <summary>Pasa los puestos de sus atletas al palmarés, les avisa y marca la competencia como realizada.</summary>
        /// <summary>Convocar a un atleta que todavía no tiene cuenta.</summary>
        [HttpPost("{id:guid}/guests")]
        public async Task<ActionResult<ResponseContract<CompetitionDto>>> AddGuest(Guid id, SaveCompetitionGuestDto dto, CancellationToken ct)
            => FromResult(await service.AddGuestAsync(User.GetUserId(), id, dto, ct));

        [HttpDelete("{id:guid}/guests/{guestId:guid}")]
        public async Task<ActionResult<ResponseContract<CompetitionDto>>> RemoveGuest(Guid id, Guid guestId, CancellationToken ct)
            => FromResult(await service.RemoveGuestAsync(User.GetUserId(), id, guestId, ct));

        /// <summary>Posibles cuentas (por el nombre) de quienes no tenían cuenta en la competencia.</summary>
        [HttpGet("{id:guid}/matches")]
        public async Task<ActionResult<ResponseContract<List<CompetitionMatchDto>>>> Matches(Guid id, CancellationToken ct)
            => FromResult(await service.MatchesAsync(User.GetUserId(), id, ct));

        /// <summary>«Es la misma persona»: une a quien no tenía cuenta con esa cuenta.</summary>
        [HttpPost("{id:guid}/matches/{matchId:guid}/link")]
        public async Task<ActionResult<ResponseContract<List<CompetitionMatchDto>>>> LinkMatch(Guid id, Guid matchId, CancellationToken ct)
            => FromResult(await service.DecideMatchAsync(User.GetUserId(), id, matchId, true, ct));

        /// <summary>«No es»: la sugerencia no vuelve a aparecer.</summary>
        [HttpPost("{id:guid}/matches/{matchId:guid}/dismiss")]
        public async Task<ActionResult<ResponseContract<List<CompetitionMatchDto>>>> DismissMatch(Guid id, Guid matchId, CancellationToken ct)
            => FromResult(await service.DecideMatchAsync(User.GetUserId(), id, matchId, false, ct));

        [HttpPost("{id:guid}/entries/publish")]
        public async Task<ActionResult<ResponseContract<CompetitionBoardDto>>> PublishEntries(Guid id, CancellationToken ct)
            => FromResult(await service.PublishEntriesAsync(User.GetUserId(), id, ct));
    }

    /// <summary>ES: Lo que ve el atleta: las competencias a las que lo convocaron y sus resultados.</summary>
    [ApiController]
    [Route("api/v1/me/competitions")]
    [Authorize]
    [Produces("application/json")]
    public sealed class MyCompetitionsController(ICompetitionService service) : ApiControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<ResponseContract<List<MyCompetitionDto>>>> Mine(CancellationToken ct)
            => FromResult(await service.MineAsync(User.GetUserId(), ct));
    }
}
