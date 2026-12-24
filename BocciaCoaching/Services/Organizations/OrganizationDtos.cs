using BocciaCoaching.Models.DTO.General;

namespace BocciaCoaching.Services.Organizations
{
    // ── Back office ──────────────────────────────────────────────────

    public class OrganizationSummaryDto
    {
        public Guid OrganizationId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Kind { get; set; } = "liga";
        public string? Country { get; set; }
        public Guid? SubscriptionTypeId { get; set; }
        public string? PlanName { get; set; }
        public int CoachSeats { get; set; }
        public int AthleteSeats { get; set; }
        /// <summary>ES: Cupos ocupados (miembros activos + invitaciones pendientes).</summary>
        public int CoachesUsed { get; set; }
        public int AthletesUsed { get; set; }
        /// <summary>ES: Cupos del equipo biomédico y cuántos están ocupados.</summary>
        public int BiomedSeats { get; set; }
        public int BiomedUsed { get; set; }
        public DateTime? EndsAt { get; set; }
        public string? ShortName { get; set; }
        /// <summary>ES: Logo (data URL). Solo viene en las entidades que administro.</summary>
        public string? Logo { get; set; }
        public string Status { get; set; } = "active";
        /// <summary>ES: Activa y sin vencer: los miembros usan su plan y se puede invitar.</summary>
        public bool IsCurrent { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public sealed class OrganizationAdminDto
    {
        public Guid MemberId { get; set; }
        public Guid UserId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Email { get; set; }
    }

    public sealed class OrganizationDetailDto : OrganizationSummaryDto
    {
        public string? Notes { get; set; }
        public List<OrganizationAdminDto> Admins { get; set; } = new();
        public int Teams { get; set; }
    }

    public sealed class AdminOrganizationQuery : PageQuery
    {
        public string? Search { get; set; }
    }

    public sealed class SaveOrganizationDto
    {
        public string? Name { get; set; }
        public string? Kind { get; set; }
        public string? Country { get; set; }
        public Guid? SubscriptionTypeId { get; set; }
        public int CoachSeats { get; set; }
        public int AthleteSeats { get; set; }
        /// <summary>ES: Cupos del equipo biomédico (null = no cambiar).</summary>
        public int? BiomedSeats { get; set; }
        public DateTime? EndsAt { get; set; }
        public string? Status { get; set; }
        public string? Notes { get; set; }
        /// <summary>ES: Solo al crear: correo de la cuenta que la administra.</summary>
        public string? AdminEmail { get; set; }
    }

    public sealed class AddOrganizationAdminDto
    {
        public string? Email { get; set; }
    }

    // ── App: administrador de la entidad ─────────────────────────────

    public sealed class OrgKpisDto
    {
        public int Days { get; set; } = 30;
        public int Evaluations { get; set; }
        public int EvaluationsPrevious { get; set; }
        public int SessionsDone { get; set; }
        public int SessionsPlanned { get; set; }
        public int SessionsDonePrevious { get; set; }
        /// <summary>ES: Efectividad promedio (%) de las evaluaciones del periodo.</summary>
        public double? AverageEffectiveness { get; set; }
        public double? AverageEffectivenessPrevious { get; set; }
        /// <summary>ES: Atletas activos sin evaluaciones ni sesiones en el periodo.</summary>
        public int InactiveAthletes { get; set; }
    }

    public sealed class OrgTeamSummaryDto
    {
        public Guid TeamId { get; set; }
        public string Name { get; set; } = string.Empty;
        public List<string> Categories { get; set; } = new();
        public Guid? CoachUserId { get; set; }
        public string? CoachName { get; set; }
        public int Athletes { get; set; }
    }

    public sealed class OrgHomeDto
    {
        public OrganizationSummaryDto Organization { get; set; } = new();
        public OrgKpisDto Kpis { get; set; } = new();
        public List<OrgTeamSummaryDto> Teams { get; set; } = new();
        public int AthletesWithoutTeam { get; set; }
        public int PendingInvitations { get; set; }
    }

    public sealed class OrgMemberDto
    {
        public Guid MemberId { get; set; }
        public Guid? UserId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Email { get; set; }
        /// <summary>ES: admin | coach | athlete | biomed.</summary>
        public string Role { get; set; } = "athlete";
        /// <summary>ES: invited | active.</summary>
        public string Status { get; set; } = "active";
        public string? Category { get; set; }
        /// <summary>ES: Equipos del miembro (en el equipo biomédico: los que atiende; vacío = todos).</summary>
        public List<string> Teams { get; set; } = new();
        /// <summary>ES: Solo equipo biomédico: physio | doctor | trainer | psych.</summary>
        public string? Specialty { get; set; }
        public bool? ScopeAllAthletes { get; set; }
        /// <summary>ES: Solo equipo biomédico activo: atletas que atiende y cuántos lo autorizaron.</summary>
        public int? AthletesInScope { get; set; }
        public int? AthletesAuthorized { get; set; }
        public DateTime InvitedAt { get; set; }
        public DateTime? JoinedAt { get; set; }

        /// <summary>ES: Antiguos atletas: cuándo salieron (Status removed = lo retiró la entidad; left = se fue).</summary>
        public DateTime? EndedAt { get; set; }
    }

    public sealed class InviteOrgMemberDto
    {
        public string? Email { get; set; }
        /// <summary>ES: coach | athlete | biomed.</summary>
        public string? Role { get; set; }
        public Guid? TeamId { get; set; }
        /// <summary>ES: Equipo biomédico: physio | doctor | trainer | psych.</summary>
        public string? Specialty { get; set; }
        /// <summary>ES: Equipo biomédico: equipos cuyos atletas atiende (vacío = todos los atletas).</summary>
        public List<Guid>? TeamIds { get; set; }
    }

    public sealed class OrgTeamAthleteDto
    {
        public Guid UserId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Category { get; set; }
    }

    public sealed class OrgTeamDto
    {
        public Guid TeamId { get; set; }
        public string Name { get; set; } = string.Empty;
        public List<string> Categories { get; set; } = new();
        public Guid? CoachUserId { get; set; }
        public string? CoachName { get; set; }
        public List<OrgTeamAthleteDto> Athletes { get; set; } = new();
    }

    public sealed class SaveOrgTeamDto
    {
        public string? Name { get; set; }
        /// <summary>ES: BC1, BC2, BC3, BC4 (varias).</summary>
        public List<string>? Categories { get; set; }
        /// <summary>ES: Entrenador de la entidad a cargo (null o vacío = sin entrenador).</summary>
        public Guid? CoachUserId { get; set; }
    }

    public sealed class OrgTeamAthletesDto
    {
        public List<Guid> UserIds { get; set; } = new();
    }

    public sealed class OrgPerformanceRowDto
    {
        public Guid UserId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Category { get; set; }
        public List<string> Teams { get; set; } = new();
        public List<string> Coaches { get; set; } = new();
        public DateTime? LastEvaluationDate { get; set; }
        /// <summary>ES: strength | direction | saremas.</summary>
        public string? LastEvaluationKind { get; set; }
        public double? LastEffectiveness { get; set; }
        /// <summary>ES: Efectividad de las últimas evaluaciones, de la más antigua a la más reciente.</summary>
        public List<double> Trend { get; set; } = new();
        public int Evaluations { get; set; }
        public int SessionsDone { get; set; }
        public int SessionsPlanned { get; set; }
    }

    public sealed class OrgPerformanceDto
    {
        public OrgKpisDto Kpis { get; set; } = new();
        public List<OrgPerformanceRowDto> Athletes { get; set; } = new();
    }

    // ── App: entrenadores y atletas ──────────────────────────────────

    public sealed class MyOrgMembershipDto
    {
        public Guid MemberId { get; set; }
        public Guid OrganizationId { get; set; }
        public string OrganizationName { get; set; } = string.Empty;
        public string Kind { get; set; } = "liga";
        public string Role { get; set; } = "athlete";
        public string Status { get; set; } = "invited";
        public string? InvitedBy { get; set; }
        public string? TeamName { get; set; }
        /// <summary>ES: Equipo biomédico: physio | doctor | trainer | psych.</summary>
        public string? Specialty { get; set; }
        public string? PlanName { get; set; }
        public DateTime InvitedAt { get; set; }
        public DateTime? JoinedAt { get; set; }
        /// <summary>ES: Motivo por el que no puede aceptar (rol distinto, sin cupos, vencida...).</summary>
        public string? CannotAcceptReason { get; set; }
        public string? OrganizationLogo { get; set; }
        public string? OrganizationDescription { get; set; }
    }

    public sealed class MyOrganizationsDto
    {
        public List<MyOrgMembershipDto> Invitations { get; set; } = new();
        public List<MyOrgMembershipDto> Memberships { get; set; } = new();
    }

    // ── Perfil de la entidad ─────────────────────────────────────────

    public sealed class OrgAffiliationDto
    {
        public string Name { get; set; } = string.Empty;
        /// <summary>ES: Texto libre: federación nacional, comité paralímpico, federación internacional...</summary>
        public string? Kind { get; set; }
        public string? Code { get; set; }
    }

    public class OrganizationProfileBase
    {
        public string? Name { get; set; }
        public string? Kind { get; set; }
        public string? ShortName { get; set; }
        public string? Description { get; set; }
        public string? Website { get; set; }
        public string? Social { get; set; }
        public string? CountryCode { get; set; }
        public string? SubdivisionCode { get; set; }
        public string? MunicipalityCode { get; set; }
        public string? City { get; set; }
        public string? PostalCode { get; set; }
        public string? Address { get; set; }
        public string? ContactEmail { get; set; }
        public string? Phone { get; set; }
        public string? LegalName { get; set; }
        public string? TaxIdType { get; set; }
        public string? TaxId { get; set; }
        public string? RegistryNumber { get; set; }
        public string? RegistryIssuer { get; set; }
        public DateTime? FoundedOn { get; set; }
        public string? RepName { get; set; }
        public string? RepTitle { get; set; }
        public string? RepDocType { get; set; }
        public string? RepDocNumber { get; set; }
        public List<OrgAffiliationDto> Affiliations { get; set; } = new();
    }

    public sealed class OrganizationProfileDto : OrganizationProfileBase
    {
        public Guid OrganizationId { get; set; }
        /// <summary>ES: Logo (data URL) o null.</summary>
        public string? Logo { get; set; }
        public string? CountryName { get; set; }
        public string? SubdivisionName { get; set; }
        public string? MunicipalityName { get; set; }
        /// <summary>ES: Razón social, identificación fiscal y representante legal diligenciados.</summary>
        public bool LegalComplete { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public sealed class SaveOrganizationProfileDto : OrganizationProfileBase
    {
        /// <summary>ES: Logo nuevo (base64 o data URL). Null = se conserva el actual.</summary>
        public string? Logo { get; set; }
        public bool RemoveLogo { get; set; }
    }
}
