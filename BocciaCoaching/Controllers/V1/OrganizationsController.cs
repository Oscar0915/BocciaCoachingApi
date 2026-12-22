using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Organizations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: Administración de una entidad (federación, liga, club) desde la app: miembros, invitaciones,
    /// equipos y rendimiento de los atletas.
    /// </summary>
    [Route("api/v1/organizations")]
    [Tags("Entidades")]
    [Authorize(Roles = AuthRoles.Entity + "," + AuthRoles.Admin)]
    public sealed class OrganizationsController(IOrganizationService service) : ApiControllerBase
    {
        /// <summary>Entidades que administro.</summary>
        [HttpGet("mine")]
        public async Task<ActionResult<ResponseContract<List<OrganizationSummaryDto>>>> Mine(CancellationToken ct)
            => FromResult(await service.MineAsAdminAsync(User.GetUserId(), ct));

        [HttpGet("{orgId:guid}/home")]
        public async Task<ActionResult<ResponseContract<OrgHomeDto>>> Home(Guid orgId, CancellationToken ct)
            => FromResult(await service.HomeAsync(User.GetUserId(), orgId, ct));

        [HttpGet("{orgId:guid}/members")]
        public async Task<ActionResult<ResponseContract<List<OrgMemberDto>>>> Members(Guid orgId, CancellationToken ct)
            => FromResult(await service.MembersAsync(User.GetUserId(), orgId, ct));

        /// <summary>Atletas que salieron: la entidad ve su historial hasta la fecha de salida.</summary>
        [HttpGet("{orgId:guid}/former-athletes")]
        public async Task<ActionResult<ResponseContract<List<OrgMemberDto>>>> FormerAthletes(Guid orgId, CancellationToken ct)
            => FromResult(await service.FormerAthletesAsync(User.GetUserId(), orgId, ct));

        /// <summary>Invita por correo a un entrenador o atleta (ocupa un cupo mientras está pendiente).</summary>
        [HttpPost("{orgId:guid}/invitations")]
        public async Task<ActionResult<ResponseContract<OrgMemberDto>>> Invite(Guid orgId, InviteOrgMemberDto dto, CancellationToken ct)
            => FromResult(await service.InviteAsync(User.GetUserId(), orgId, dto, ct));

        [HttpPost("{orgId:guid}/invitations/{memberId:guid}/resend")]
        public async Task<ActionResult<ResponseContract<bool>>> Resend(Guid orgId, Guid memberId, CancellationToken ct)
            => FromResult(await service.ResendAsync(User.GetUserId(), orgId, memberId, ct));

        /// <summary>Cancela una invitación o retira a un miembro (su cupo se libera).</summary>
        [HttpDelete("{orgId:guid}/members/{memberId:guid}")]
        public async Task<ActionResult<ResponseContract<bool>>> Remove(Guid orgId, Guid memberId, CancellationToken ct)
            => FromResult(await service.RemoveMemberAsync(User.GetUserId(), orgId, memberId, ct));

        [HttpGet("{orgId:guid}/teams")]
        public async Task<ActionResult<ResponseContract<List<OrgTeamDto>>>> Teams(Guid orgId, CancellationToken ct)
            => FromResult(await service.TeamsAsync(User.GetUserId(), orgId, ct));

        [HttpPost("{orgId:guid}/teams")]
        public async Task<ActionResult<ResponseContract<OrgTeamDto>>> CreateTeam(Guid orgId, SaveOrgTeamDto dto, CancellationToken ct)
            => FromResult(await service.CreateTeamAsync(User.GetUserId(), orgId, dto, ct));

        [HttpPut("{orgId:guid}/teams/{teamId:guid}")]
        public async Task<ActionResult<ResponseContract<OrgTeamDto>>> UpdateTeam(Guid orgId, Guid teamId, SaveOrgTeamDto dto, CancellationToken ct)
            => FromResult(await service.UpdateTeamAsync(User.GetUserId(), orgId, teamId, dto, ct));

        [HttpPost("{orgId:guid}/teams/{teamId:guid}/athletes")]
        public async Task<ActionResult<ResponseContract<OrgTeamDto>>> AddAthletes(Guid orgId, Guid teamId, OrgTeamAthletesDto dto, CancellationToken ct)
            => FromResult(await service.AddTeamAthletesAsync(User.GetUserId(), orgId, teamId, dto, ct));

        [HttpDelete("{orgId:guid}/teams/{teamId:guid}/athletes/{athleteId:guid}")]
        public async Task<ActionResult<ResponseContract<OrgTeamDto>>> RemoveAthlete(Guid orgId, Guid teamId, Guid athleteId, CancellationToken ct)
            => FromResult(await service.RemoveTeamAthleteAsync(User.GetUserId(), orgId, teamId, athleteId, ct));

        /// <summary>Perfil de la entidad: identidad, ubicación, datos legales, representante y afiliaciones.</summary>
        [HttpGet("{orgId:guid}/profile")]
        public async Task<ActionResult<ResponseContract<OrganizationProfileDto>>> Profile(Guid orgId, CancellationToken ct)
            => FromResult(await service.ProfileAsync(User.GetUserId(), orgId, ct));

        [HttpPut("{orgId:guid}/profile")]
        [RequestSizeLimit(4_000_000)]
        public async Task<ActionResult<ResponseContract<OrganizationProfileDto>>> SaveProfile(Guid orgId, SaveOrganizationProfileDto dto, CancellationToken ct)
            => FromResult(await service.SaveProfileAsync(User.GetUserId(), orgId, dto, ct));

        /// <summary>Rendimiento de los atletas (por defecto los últimos 30 días).</summary>
        [HttpGet("{orgId:guid}/performance")]
        public async Task<ActionResult<ResponseContract<OrgPerformanceDto>>> Performance(Guid orgId, [FromQuery] Guid? teamId,
            [FromQuery] string? category, [FromQuery] int days = 30, CancellationToken ct = default)
            => FromResult(await service.PerformanceAsync(User.GetUserId(), orgId, teamId, category, days, ct));
    }

    /// <summary>ES: Invitaciones y membresías de entidades del usuario (entrenador o atleta).</summary>
    [Route("api/v1/me/organizations")]
    [Tags("Entidades")]
    [Authorize]
    public sealed class MyOrganizationsController(IOrganizationService service) : ApiControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<ResponseContract<MyOrganizationsDto>>> Get(CancellationToken ct)
            => FromResult(await service.MyOrganizationsAsync(User.GetUserId(), ct));

        /// <summary>Acepta: usa el plan de la entidad y autoriza que vea su rendimiento.</summary>
        [HttpPost("invitations/{memberId:guid}/accept")]
        public async Task<ActionResult<ResponseContract<MyOrganizationsDto>>> Accept(Guid memberId, CancellationToken ct)
            => FromResult(await service.AcceptAsync(User.GetUserId(), memberId, ct));

        [HttpPost("invitations/{memberId:guid}/decline")]
        public async Task<ActionResult<ResponseContract<MyOrganizationsDto>>> Decline(Guid memberId, CancellationToken ct)
            => FromResult(await service.DeclineAsync(User.GetUserId(), memberId, ct));

        /// <summary>Sale de la entidad: deja de verse su rendimiento y su cupo se libera.</summary>
        [HttpDelete("{orgId:guid}")]
        public async Task<ActionResult<ResponseContract<MyOrganizationsDto>>> Leave(Guid orgId, CancellationToken ct)
            => FromResult(await service.LeaveAsync(User.GetUserId(), orgId, ct));
    }
}

namespace BocciaCoaching.Controllers.V1.Admin
{
    /// <summary>ES: Entidades y sus paquetes (back office, solo Admin).</summary>
    [Route("api/v1/admin/organizations")]
    [Tags("Back office · Entidades")]
    [Authorize(Roles = AuthRoles.Admin)]
    public sealed class AdminOrganizationsController(IOrganizationService service) : ApiControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<ResponseContract<PagedResult<OrganizationSummaryDto>>>> Search([FromQuery] AdminOrganizationQuery query, CancellationToken ct)
            => FromResult(await service.AdminSearchAsync(query, ct));

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<ResponseContract<OrganizationDetailDto>>> Get(Guid id, CancellationToken ct)
            => FromResult(await service.AdminGetAsync(id, ct));

        [HttpPost]
        public async Task<ActionResult<ResponseContract<OrganizationDetailDto>>> Create(SaveOrganizationDto dto, CancellationToken ct)
            => FromResult(await service.AdminCreateAsync(User.GetUserId(), dto, ct));

        [HttpPut("{id:guid}")]
        public async Task<ActionResult<ResponseContract<OrganizationDetailDto>>> Update(Guid id, SaveOrganizationDto dto, CancellationToken ct)
            => FromResult(await service.AdminUpdateAsync(id, dto, ct));

        [HttpGet("{id:guid}/profile")]
        public async Task<ActionResult<ResponseContract<OrganizationProfileDto>>> Profile(Guid id, CancellationToken ct)
            => FromResult(await service.AdminProfileAsync(id, ct));

        [HttpPost("{id:guid}/admins")]
        public async Task<ActionResult<ResponseContract<OrganizationDetailDto>>> AddAdmin(Guid id, AddOrganizationAdminDto dto, CancellationToken ct)
            => FromResult(await service.AdminAddAdminAsync(id, User.GetUserId(), dto, ct));

        /// <summary>Miembros de la entidad (consulta del back office).</summary>
        [HttpGet("{id:guid}/members")]
        public async Task<ActionResult<ResponseContract<List<OrgMemberDto>>>> Members(Guid id, CancellationToken ct)
            => FromResult(await service.AdminMembersAsync(id, ct));

        /// <summary>Equipos de la entidad con sus integrantes (consulta del back office).</summary>
        [HttpGet("{id:guid}/teams")]
        public async Task<ActionResult<ResponseContract<List<OrgTeamDto>>>> Teams(Guid id, CancellationToken ct)
            => FromResult(await service.AdminTeamsAsync(id, ct));

        /// <summary>Pagos y renovaciones del paquete.</summary>
        [HttpGet("{id:guid}/payments")]
        public async Task<ActionResult<ResponseContract<List<OrgPaymentDto>>>> Payments(Guid id, CancellationToken ct)
            => FromResult(await service.AdminPaymentsAsync(id, ct));

        /// <summary>Registra un pago y, si se pide, extiende la vigencia del paquete.</summary>
        [HttpPost("{id:guid}/payments")]
        public async Task<ActionResult<ResponseContract<OrganizationDetailDto>>> AddPayment(Guid id, SaveOrgPaymentDto dto, CancellationToken ct)
            => FromResult(await service.AdminAddPaymentAsync(User.GetUserId(), id, dto, ct));

        [HttpDelete("{id:guid}/admins/{memberId:guid}")]
        public async Task<ActionResult<ResponseContract<OrganizationDetailDto>>> RemoveAdmin(Guid id, Guid memberId, CancellationToken ct)
            => FromResult(await service.AdminRemoveAdminAsync(id, memberId, ct));
    }
}
