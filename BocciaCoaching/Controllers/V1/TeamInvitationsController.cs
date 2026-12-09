using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Notification;
using BocciaCoaching.Services.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: Invitaciones de un equipo por correo. Si el deportista ya tiene cuenta, la invitación le
    /// llega a sus notificaciones; si no, recibe un correo para crearla y, al registrarse con ese
    /// correo, la invitación aparece en sus notificaciones para aceptarla.
    /// </summary>
    [Route("api/v1/teams/{teamId:guid}/invitations")]
    [Tags("Invitaciones a equipos")]
    [Authorize(Roles = AuthRoles.Coach + "," + AuthRoles.Admin)]
    public sealed class TeamInvitationsController(ITeamInvitationService service) : ApiControllerBase
    {
        /// <summary>Invita por correo (con o sin cuenta).</summary>
        [HttpPost]
        public async Task<ActionResult<ResponseContract<TeamInvitationResultDto>>> Invite(
            Guid teamId, InviteToTeamDto dto, CancellationToken ct)
            => FromResult(await service.InviteAsync(User.GetUserId(), teamId, dto, ct));

        /// <summary>Invitaciones del equipo sin responder (con y sin cuenta).</summary>
        [HttpGet]
        public async Task<ActionResult<ResponseContract<List<TeamPendingInvitationDto>>>> Pending(Guid teamId, CancellationToken ct)
            => FromResult(await service.ListPendingAsync(User.GetUserId(), teamId, ct));

        /// <summary>Reenvía el correo (y renueva la vigencia) o recuerda la invitación en la app.</summary>
        [HttpPost("{invitationId:guid}/resend")]
        public async Task<ActionResult<ResponseContract<TeamInvitationResultDto>>> Resend(
            Guid teamId, Guid invitationId, CancellationToken ct)
            => FromResult(await service.ResendAsync(User.GetUserId(), teamId, invitationId, ct));

        [HttpDelete("{invitationId:guid}")]
        public async Task<ActionResult<ResponseContract<bool>>> Cancel(Guid teamId, Guid invitationId, CancellationToken ct)
            => FromResult(await service.CancelAsync(User.GetUserId(), teamId, invitationId, ct));
    }

    /// <summary>ES: Enlace del correo de invitación (para quien todavía no tiene cuenta).</summary>
    [Route("api/v1/team-invitations")]
    [Tags("Invitaciones a equipos")]
    public sealed class TeamInvitationLinksController(ITeamInvitationService service) : ApiControllerBase
    {
        /// <summary>Equipo, entrenador y correo de la invitación, para preparar el registro.</summary>
        [HttpGet("{token}")]
        [AllowAnonymous]
        [EnableRateLimiting(AuthenticationSetup.AuthRateLimitPolicy)]
        public async Task<ActionResult<ResponseContract<PublicTeamInvitationDto>>> Get(string token, CancellationToken ct)
            => FromResult(await service.GetByTokenAsync(token, ct));

        /// <summary>
        /// Con la sesión iniciada: pasa la invitación del enlace a mis notificaciones
        /// (aunque la cuenta tenga otro correo).
        /// </summary>
        [HttpPost("{token}/claim")]
        [Authorize]
        public async Task<ActionResult<ResponseContract<int>>> Claim(string token, CancellationToken ct)
            => FromResult(await service.ClaimTokenAsync(User.GetUserId(), token, ct));
    }
}
