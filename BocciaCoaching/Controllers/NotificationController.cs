using Microsoft.AspNetCore.Authorization;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Notification;
using BocciaCoaching.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class NotificationController : ControllerBase
    {
        private readonly INotificationService _notificationService;
        private readonly IAccessGuard _access;

        /// <summary>ES: Solo el que envía, el que recibe o un Admin acceden a un mensaje.</summary>
        private async Task<bool> IsPartyAsync(Guid messageId, bool receiverOnly = false)
        {
            if (User.IsAdmin()) return true;
            var msg = await _notificationService.GetMessageById(messageId);
            if (msg.Data is null) return false;
            var me = User.GetUserId();
            return msg.Data.ReceiverId == me || (!receiverOnly && msg.Data.SenderId == me);
        }

        public NotificationController(INotificationService notificationService, IAccessGuard access)
        {
            _notificationService = notificationService;
            _access = access;
        }

        [HttpGet("GetTypes")]
        public async Task<ActionResult<ResponseContract<IEnumerable<NotificationTypeDto>>>> GetTypes()
        {
            var result = await _notificationService.GetAllTypes();
            return Ok(result);
        }

        [HttpGet("GetType/{id}")]
        public async Task<ActionResult<ResponseContract<NotificationTypeDto>>> GetTypeById(Guid id)
        {
            var result = await _notificationService.GetTypeById(id);
            return Ok(result);
        }

        [Authorize(Roles = AuthRoles.Admin)]
        [HttpPost("CreateType")]
        public async Task<ActionResult<ResponseContract<bool>>> CreateType([FromBody] RequestCreateNotificationTypeDto type)
        {
            var result = await _notificationService.CreateType(type);
            return Ok(result);
        }

        [Authorize(Roles = AuthRoles.Admin)]
        [HttpPut("UpdateType")]
        public async Task<ActionResult<ResponseContract<bool>>> UpdateType([FromBody] RequestUpdateNotificationTypeDto type)
        {
            var result = await _notificationService.UpdateType(type);
            return Ok(result);
        }

        [HttpGet("GetMessage/{id}")]
        public async Task<ActionResult<ResponseContract<NotificationMessageDto>>> GetMessageById(Guid id)
        {
            if (!(await IsPartyAsync(id))) return this.Denied<NotificationMessageDto>();
            var result = await _notificationService.GetMessageById(id);
            return Ok(result);
        }

        [HttpPost("CreateMessage")]
        public async Task<ActionResult<ResponseContract<bool>>> CreateMessage([FromBody] RequestCreateNotificationMessageDto message)
        {
            if (!(_access.IsSelfOrAdmin(User, message.SenderId))) return this.Denied<bool>();
            var result = await _notificationService.CreateMessage(message);
            return Ok(result);
        }

        [HttpPut("UpdateMessage")]
        public async Task<ActionResult<ResponseContract<bool>>> UpdateMessage([FromBody] RequestUpdateNotificationMessageDto message)
        {
            if (!(_access.IsSelfOrAdmin(User, message.SenderId) && await IsPartyAsync(message.NotificationMessageId))) return this.Denied<bool>();
            var result = await _notificationService.UpdateMessage(message);
            return Ok(result);
        }

        [HttpGet("GetMessagesByCoach/{coachId}")]
        public async Task<ActionResult<ResponseContract<IEnumerable<NotificationMessageDto>>>> GetMessagesByCoach(Guid coachId, [FromQuery] int? page = null, [FromQuery] int? pageSize = null)
        {
            if (!(_access.IsSelfOrAdmin(User, coachId))) return this.Denied<IEnumerable<NotificationMessageDto>>();
            var result = await _notificationService.GetMessagesByCoach(coachId, page, pageSize);
            return Ok(result);
        }

        [HttpGet("GetMessagesByAthlete/{athleteId}")]
        public async Task<ActionResult<ResponseContract<IEnumerable<NotificationMessageDto>>>> GetMessagesByAthlete(Guid athleteId, [FromQuery] int? page = null, [FromQuery] int? pageSize = null)
        {
            if (!(_access.IsSelfOrAdmin(User, athleteId))) return this.Denied<IEnumerable<NotificationMessageDto>>();
            var result = await _notificationService.GetMessagesByAthlete(athleteId, page, pageSize);
            return Ok(result);
        }

        /// <summary>
        /// Enviar invitación a un atleta para unirse a un equipo
        /// </summary>
        [HttpPost("SendTeamInvitation")]
        public async Task<ActionResult<ResponseContract<bool>>> SendTeamInvitation([FromBody] SendTeamInvitationDto dto)
        {
            if (!(_access.IsSelfOrAdmin(User, dto.CoachId) && await _access.CanManageTeamAsync(User, dto.TeamId, HttpContext.RequestAborted))) return this.Denied<bool>();
            if (await _access.TeamOrganizationNameAsync(dto.TeamId, HttpContext.RequestAborted) is { } orgName)
                return this.Denied<bool>(OrgAccess.ManagedByOrganization(orgName));
            var result = await _notificationService.SendTeamInvitation(dto.CoachId, dto.Email, dto.TeamId, dto.Message);
            return Ok(result);
        }

        /// <summary>
        /// Aceptar invitación de equipo
        /// </summary>
        [HttpPut("AcceptTeamInvitation/{notificationMessageId}")]
        public async Task<ActionResult<ResponseContract<bool>>> AcceptTeamInvitation(Guid notificationMessageId)
        {
            if (!(await IsPartyAsync(notificationMessageId, receiverOnly: true))) return this.Denied<bool>();
            var result = await _notificationService.AcceptTeamInvitation(notificationMessageId);
            return Ok(result);
        }
    }
}
