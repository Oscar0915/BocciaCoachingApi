using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using System.Text.Json;
using BocciaCoaching.Services.BackOffice;
using BocciaCoaching.Services.Biomedical;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Services.Planning;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Organizations
{
    public interface IOrganizationService
    {
        // Back office
        Task<ResponseContract<PagedResult<OrganizationSummaryDto>>> AdminSearchAsync(AdminOrganizationQuery query, CancellationToken ct = default);
        Task<ResponseContract<OrganizationDetailDto>> AdminGetAsync(Guid id, CancellationToken ct = default);
        Task<ResponseContract<OrganizationDetailDto>> AdminCreateAsync(Guid actorId, SaveOrganizationDto dto, CancellationToken ct = default);
        Task<ResponseContract<OrganizationDetailDto>> AdminUpdateAsync(Guid id, SaveOrganizationDto dto, CancellationToken ct = default);
        Task<ResponseContract<OrganizationDetailDto>> AdminAddAdminAsync(Guid id, Guid actorId, AddOrganizationAdminDto dto, CancellationToken ct = default);
        Task<ResponseContract<OrganizationDetailDto>> AdminRemoveAdminAsync(Guid id, Guid memberId, CancellationToken ct = default);

        // Administrador de la entidad
        Task<ResponseContract<List<OrganizationSummaryDto>>> MineAsAdminAsync(Guid userId, CancellationToken ct = default);
        Task<ResponseContract<OrgHomeDto>> HomeAsync(Guid userId, Guid orgId, CancellationToken ct = default);
        Task<ResponseContract<List<OrgMemberDto>>> MembersAsync(Guid userId, Guid orgId, CancellationToken ct = default);
        Task<ResponseContract<List<OrgMemberDto>>> FormerAthletesAsync(Guid userId, Guid orgId, CancellationToken ct = default);

        // Back office
        Task<ResponseContract<List<OrgMemberDto>>> AdminMembersAsync(Guid orgId, CancellationToken ct = default);
        Task<ResponseContract<List<OrgTeamDto>>> AdminTeamsAsync(Guid orgId, CancellationToken ct = default);
        Task<ResponseContract<List<OrgPaymentDto>>> AdminPaymentsAsync(Guid orgId, CancellationToken ct = default);
        Task<ResponseContract<OrganizationDetailDto>> AdminAddPaymentAsync(Guid actorId, Guid orgId, SaveOrgPaymentDto dto, CancellationToken ct = default);
        Task<ResponseContract<OrgMemberDto>> InviteAsync(Guid userId, Guid orgId, InviteOrgMemberDto dto, CancellationToken ct = default);
        Task<ResponseContract<bool>> ResendAsync(Guid userId, Guid orgId, Guid memberId, CancellationToken ct = default);
        Task<ResponseContract<bool>> RemoveMemberAsync(Guid userId, Guid orgId, Guid memberId, CancellationToken ct = default);
        Task<ResponseContract<List<OrgTeamDto>>> TeamsAsync(Guid userId, Guid orgId, CancellationToken ct = default);
        Task<ResponseContract<OrgTeamDto>> CreateTeamAsync(Guid userId, Guid orgId, SaveOrgTeamDto dto, CancellationToken ct = default);
        Task<ResponseContract<OrgTeamDto>> UpdateTeamAsync(Guid userId, Guid orgId, Guid teamId, SaveOrgTeamDto dto, CancellationToken ct = default);
        Task<ResponseContract<OrgTeamDto>> AddTeamAthletesAsync(Guid userId, Guid orgId, Guid teamId, OrgTeamAthletesDto dto, CancellationToken ct = default);
        Task<ResponseContract<OrgTeamDto>> RemoveTeamAthleteAsync(Guid userId, Guid orgId, Guid teamId, Guid athleteId, CancellationToken ct = default);
        Task<ResponseContract<OrgPerformanceDto>> PerformanceAsync(Guid userId, Guid orgId, Guid? teamId, string? category, int days, CancellationToken ct = default);

        // Entrenadores y atletas
        Task<ResponseContract<MyOrganizationsDto>> MyOrganizationsAsync(Guid userId, CancellationToken ct = default);
        Task<ResponseContract<MyOrganizationsDto>> AcceptAsync(Guid userId, Guid memberId, CancellationToken ct = default);
        Task<ResponseContract<MyOrganizationsDto>> DeclineAsync(Guid userId, Guid memberId, CancellationToken ct = default);
        Task<ResponseContract<MyOrganizationsDto>> LeaveAsync(Guid userId, Guid orgId, CancellationToken ct = default);

        // Perfil de la entidad
        Task<ResponseContract<OrganizationProfileDto>> ProfileAsync(Guid userId, Guid orgId, CancellationToken ct = default);
        Task<ResponseContract<OrganizationProfileDto>> SaveProfileAsync(Guid userId, Guid orgId, SaveOrganizationProfileDto dto, CancellationToken ct = default);
        Task<ResponseContract<OrganizationProfileDto>> AdminProfileAsync(Guid orgId, CancellationToken ct = default);

        /// <summary>ES: true si el usuario administra una entidad donde el atleta es miembro activo.</summary>
        Task<bool> AdministersAthleteAsync(Guid userId, Guid athleteId, CancellationToken ct = default);

        // Registro del equipo biomédico
        /// <summary>ES: true si el correo tiene una invitación pendiente a un equipo biomédico.</summary>
        Task<bool> HasPendingBiomedInvitationAsync(string? email, CancellationToken ct = default);
        /// <summary>ES: Al crear la cuenta, acepta las invitaciones del equipo biomédico de ese correo.</summary>
        Task<int> ClaimBiomedInvitationsAsync(string? email, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Entidades (federaciones, ligas, clubes). El back office crea la entidad y su paquete (plan y cupos);
    /// sus administradores invitan entrenadores y atletas por correo, arman equipos y ven el rendimiento.
    /// Un miembro activo usa el plan de la entidad (salvo que pague uno propio) y autorizó, al aceptar, que
    /// la entidad vea su rendimiento. Puede salir cuando quiera y su cupo se libera.
    /// </summary>
    public sealed partial class OrganizationService(
        ApplicationDbContext context,
        INotifier notifier,
        BackOfficeNotifier mail,
        IConfiguration configuration,
        IBiomedService? biomedService = null,
        ImageStore? imageStore = null) : IOrganizationService
    {
        private readonly IBiomedService biomed = biomedService ?? new BiomedService(context, notifier);

        public const string TargetInvitation = "org-invitation";
        public const string TargetHome = "organization";
        private static readonly string[] Kinds = ["federacion", "liga", "club", "otra"];
        private static readonly string[] Categories = ["BC1", "BC2", "BC3", "BC4"];
        private static readonly string[] Seated = ["invited", "active"];

        private static string Name(string? first, string? last) => $"{first} {last}".Trim();
        private static DateTime Utc(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc);
        private static DateTime? Utc(DateTime? d) => d is { } v ? Utc(v) : null;
        private static string RoleLabel(string role) => role switch
        {
            "coach" => "entrenador", "admin" => "administrador", "biomed" => "equipo biomédico", _ => "atleta",
        };

        /// <summary>ES: Rol de la app que debe tener la cuenta para aceptar (el equipo biomédico lo recibe al aceptar).</summary>
        private static Guid? RequiredRoleId(string role) => role switch
        {
            "coach" => RoleIds.Coach, "athlete" => RoleIds.Athlete, _ => null,
        };
        private static bool IsCurrent(Organization o) => o.Status == "active" && (o.EndsAt == null || o.EndsAt > DateTime.UtcNow);

        private string WebLink()
        {
            var url = new[] { configuration["App:WebUrl"], configuration["Push:WebLink"], TeamInvitationService.DefaultWebUrl }
                .First(v => !string.IsNullOrWhiteSpace(v))!;
            return url.EndsWith('/') ? url : url + "/";
        }

        /// <summary>ES: Enlace que abre el registro con el correo y el rol del equipo biomédico ya elegidos.</summary>
        private string BiomedRegisterLink(string email) => $"{WebLink()}?equipo=biomedico&email={Uri.EscapeDataString(email)}";

        private static string? CleanEmail(string? email)
        {
            var e = (email ?? "").Trim().ToLowerInvariant();
            return e.Length is < 5 or > 200 || !e.Contains('@') || e.StartsWith('@') || e.EndsWith('@') || e.Contains(' ') ? null : e;
        }

        private static string? Clean(string? text, int max)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            var t = text.Trim();
            return t.Length > max ? t[..max] : t;
        }

        // ── Lecturas comunes ─────────────────────────────────────────

        private async Task<OrganizationSummaryDto> SummaryAsync(Organization o, CancellationToken ct)
        {
            var seats = await context.OrganizationMembers.AsNoTracking()
                .Where(m => m.OrganizationId == o.OrganizationId && Seated.Contains(m.Status))
                .GroupBy(m => m.Role)
                .Select(g => new { g.Key, Count = g.Count() })
                .ToListAsync(ct);
            var plan = o.SubscriptionTypeId is { } pid
                ? await context.SubscriptionTypes.AsNoTracking().Where(t => t.SubscriptionTypeId == pid).Select(t => t.Name).FirstOrDefaultAsync(ct)
                : null;
            var dto = Fill(new OrganizationSummaryDto(), o, plan,
                seats.FirstOrDefault(s => s.Key == "coach")?.Count ?? 0,
                seats.FirstOrDefault(s => s.Key == "athlete")?.Count ?? 0);
            dto.BiomedUsed = seats.FirstOrDefault(s => s.Key == "biomed")?.Count ?? 0;
            return dto;
        }

        private static T Fill<T>(T dto, Organization o, string? plan, int coaches, int athletes) where T : OrganizationSummaryDto
        {
            dto.OrganizationId = o.OrganizationId;
            dto.Name = o.Name;
            dto.Kind = o.Kind;
            dto.Country = o.Country;
            dto.SubscriptionTypeId = o.SubscriptionTypeId;
            dto.PlanName = plan;
            dto.CoachSeats = o.CoachSeats;
            dto.AthleteSeats = o.AthleteSeats;
            dto.BiomedSeats = o.BiomedSeats;
            dto.CoachesUsed = coaches;
            dto.AthletesUsed = athletes;
            dto.EndsAt = Utc(o.EndsAt);
            dto.ShortName = o.ShortName;
            dto.Status = o.Status;
            dto.IsCurrent = IsCurrent(o);
            dto.CreatedAt = Utc(o.CreatedAt);
            return dto;
        }

        /// <summary>ES: La entidad si el usuario la administra (o es Admin de la plataforma).</summary>
        private async Task<Organization?> AdministeredAsync(Guid userId, Guid orgId, CancellationToken ct)
        {
            var org = await context.Organizations.FirstOrDefaultAsync(o => o.OrganizationId == orgId, ct);
            if (org == null) return null;
            var isAdmin = await context.OrganizationMembers.AnyAsync(m =>
                m.OrganizationId == orgId && m.UserId == userId && m.Role == "admin" && m.Status == "active", ct);
            if (isAdmin) return org;
            return await context.UserRoles.AnyAsync(r => r.UserId == userId && r.RolId == RoleIds.Admin, ct) ? org : null;
        }

        private async Task<List<Guid>> ActiveMemberIdsAsync(Guid orgId, string role, CancellationToken ct) =>
            await context.OrganizationMembers.AsNoTracking()
                .Where(m => m.OrganizationId == orgId && m.Role == role && m.Status == "active" && m.UserId != null)
                .Select(m => m.UserId!.Value)
                .ToListAsync(ct);

        public async Task<bool> AdministersAthleteAsync(Guid userId, Guid athleteId, CancellationToken ct = default) =>
            await context.OrganizationMembers.AsNoTracking().AnyAsync(a =>
                a.UserId == userId && a.Role == "admin" && a.Status == "active" &&
                context.OrganizationMembers.Any(m => m.OrganizationId == a.OrganizationId && m.UserId == athleteId &&
                                                     m.Role == "athlete" && m.Status == "active"), ct);

        // ── Back office ──────────────────────────────────────────────

        public async Task<ResponseContract<PagedResult<OrganizationSummaryDto>>> AdminSearchAsync(AdminOrganizationQuery query, CancellationToken ct = default)
        {
            var q = context.Organizations.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var s = query.Search.Trim().ToLower();
                q = q.Where(o => o.Name.ToLower().Contains(s) || (o.Country != null && o.Country.ToLower().Contains(s)));
            }
            var total = await q.CountAsync(ct);
            var page = Math.Max(1, query.Page);
            var size = Math.Clamp(query.PageSize, 1, 100);
            var rows = await q.OrderBy(o => o.Name).Skip((page - 1) * size).Take(size).ToListAsync(ct);
            var items = new List<OrganizationSummaryDto>();
            foreach (var o in rows) items.Add(await SummaryAsync(o, ct));
            return ResponseContract<PagedResult<OrganizationSummaryDto>>.Ok(new PagedResult<OrganizationSummaryDto>
            {
                Page = page, PageSize = size, TotalItems = total, Items = items,
            });
        }

        public async Task<ResponseContract<OrganizationDetailDto>> AdminGetAsync(Guid id, CancellationToken ct = default)
        {
            var o = await context.Organizations.AsNoTracking().FirstOrDefaultAsync(x => x.OrganizationId == id, ct);
            if (o == null) return ResponseContract<OrganizationDetailDto>.NotFound("La entidad no existe.");
            var s = await SummaryAsync(o, ct);
            var dto = Fill(new OrganizationDetailDto(), o, s.PlanName, s.CoachesUsed, s.AthletesUsed);
            dto.BiomedUsed = s.BiomedUsed;
            dto.Notes = o.Notes;
            dto.Teams = await context.Teams.CountAsync(t => t.OrganizationId == id && t.Status != false, ct);
            dto.Admins = await context.OrganizationMembers.AsNoTracking()
                .Where(m => m.OrganizationId == id && m.Role == "admin" && m.Status == "active" && m.UserId != null)
                .Join(context.Users, m => m.UserId, u => u.UserId, (m, u) => new OrganizationAdminDto
                {
                    MemberId = m.OrganizationMemberId,
                    UserId = u.UserId,
                    Name = (u.FirstName + " " + u.LastName).Trim(),
                    Email = u.Email,
                })
                .ToListAsync(ct);
            return ResponseContract<OrganizationDetailDto>.Ok(dto);
        }

        private async Task<string?> ValidateAsync(SaveOrganizationDto dto, CancellationToken ct)
        {
            var name = Clean(dto.Name, 120);
            if (name == null || name.Length < 3) return "Escribe el nombre de la entidad (mínimo 3 letras).";
            if (!Kinds.Contains((dto.Kind ?? "").Trim().ToLowerInvariant())) return "Elige el tipo de entidad.";
            if (dto.CoachSeats is < 0 or > 1000 || dto.AthleteSeats is < 0 or > 5000 || dto.BiomedSeats is < 0 or > 200) return "Revisa los cupos.";
            if (dto.SubscriptionTypeId is { } pid &&
                !await context.SubscriptionTypes.AnyAsync(t => t.SubscriptionTypeId == pid && t.IsActive, ct))
                return "El plan no existe o está inactivo.";
            // Los miembros son entrenadores y atletas: un plan de un solo rol dejaría sin funciones a los demás.
            if (dto.SubscriptionTypeId is { } roleId &&
                await context.SubscriptionTypes.AnyAsync(t => t.SubscriptionTypeId == roleId && (t.Audience == "coach" || t.Audience == "athlete"), ct))
                return "Ese plan es de un solo rol. Para una entidad elige un plan de entidades.";
            if (dto.Status != null && dto.Status is not ("active" or "suspended")) return "Estado no válido.";
            return null;
        }

        private static void Apply(Organization o, SaveOrganizationDto dto)
        {
            o.Name = Clean(dto.Name, 120)!;
            o.Kind = dto.Kind!.Trim().ToLowerInvariant();
            o.Country = Clean(dto.Country, 60);
            o.SubscriptionTypeId = dto.SubscriptionTypeId;
            o.CoachSeats = dto.CoachSeats;
            o.AthleteSeats = dto.AthleteSeats;
            if (dto.BiomedSeats is { } biomedSeats) o.BiomedSeats = biomedSeats;
            o.EndsAt = dto.EndsAt?.ToUniversalTime();
            o.Status = dto.Status ?? o.Status;
            o.Notes = Clean(dto.Notes, 1000);
        }

        public async Task<ResponseContract<OrganizationDetailDto>> AdminCreateAsync(Guid actorId, SaveOrganizationDto dto, CancellationToken ct = default)
        {
            if (await ValidateAsync(dto, ct) is { } error) return ResponseContract<OrganizationDetailDto>.Invalid(error);
            var email = CleanEmail(dto.AdminEmail);
            User? admin = null;
            if (email != null)
            {
                admin = await context.Users.FirstOrDefaultAsync(u => u.Email != null && u.Email.ToLower() == email && u.DeletedAt == null, ct);
                if (admin == null)
                    return ResponseContract<OrganizationDetailDto>.Invalid("No hay una cuenta con ese correo. Créala primero en Usuarios.");
            }
            var org = new Organization { OrganizationId = Guid.NewGuid(), CreatedAt = DateTime.UtcNow, Status = "active", BiomedSeats = 5 };
            Apply(org, dto);
            context.Organizations.Add(org);
            await context.SaveChangesAsync(ct);
            if (admin != null) await AddAdminAsync(org, admin, actorId, ct);
            return await AdminGetAsync(org.OrganizationId, ct);
        }

        public async Task<ResponseContract<OrganizationDetailDto>> AdminUpdateAsync(Guid id, SaveOrganizationDto dto, CancellationToken ct = default)
        {
            var org = await context.Organizations.FirstOrDefaultAsync(o => o.OrganizationId == id, ct);
            if (org == null) return ResponseContract<OrganizationDetailDto>.NotFound("La entidad no existe.");
            if (await ValidateAsync(dto, ct) is { } error) return ResponseContract<OrganizationDetailDto>.Invalid(error);
            Apply(org, dto);
            org.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            return await AdminGetAsync(id, ct);
        }

        public async Task<ResponseContract<OrganizationDetailDto>> AdminAddAdminAsync(Guid id, Guid actorId, AddOrganizationAdminDto dto, CancellationToken ct = default)
        {
            var org = await context.Organizations.FirstOrDefaultAsync(o => o.OrganizationId == id, ct);
            if (org == null) return ResponseContract<OrganizationDetailDto>.NotFound("La entidad no existe.");
            var email = CleanEmail(dto.Email);
            if (email == null) return ResponseContract<OrganizationDetailDto>.Invalid("Escribe un correo válido.");
            var user = await context.Users.FirstOrDefaultAsync(u => u.Email != null && u.Email.ToLower() == email && u.DeletedAt == null, ct);
            if (user == null) return ResponseContract<OrganizationDetailDto>.Invalid("No hay una cuenta con ese correo. Créala primero en Usuarios.");
            if (await context.OrganizationMembers.AnyAsync(m => m.OrganizationId == id && m.UserId == user.UserId && m.Role == "admin" && m.Status == "active", ct))
                return ResponseContract<OrganizationDetailDto>.Conflict("Esa cuenta ya administra la entidad.");
            await AddAdminAsync(org, user, actorId, ct);
            return await AdminGetAsync(id, ct);
        }

        private async Task AddAdminAsync(Organization org, User user, Guid actorId, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            context.OrganizationMembers.Add(new OrganizationMember
            {
                OrganizationMemberId = Guid.NewGuid(),
                OrganizationId = org.OrganizationId,
                UserId = user.UserId,
                Email = user.Email?.ToLowerInvariant(),
                Role = "admin",
                Status = "active",
                InvitedById = actorId,
                InvitedAt = now,
                JoinedAt = now,
            });
            if (!await context.UserRoles.AnyAsync(r => r.UserId == user.UserId && r.RolId == RoleIds.Entity, ct))
                context.UserRoles.Add(new UserRol { Id = Guid.NewGuid(), UserId = user.UserId, RolId = RoleIds.Entity, DateCreation = now });
            await context.SaveChangesAsync(ct);
            await mail.OrganizationAdminAddedAsync(user.Email, user.FirstName, org.Name, WebLink());
        }

        public async Task<ResponseContract<OrganizationDetailDto>> AdminRemoveAdminAsync(Guid id, Guid memberId, CancellationToken ct = default)
        {
            var m = await context.OrganizationMembers.FirstOrDefaultAsync(x =>
                x.OrganizationMemberId == memberId && x.OrganizationId == id && x.Role == "admin" && x.Status == "active", ct);
            if (m == null) return ResponseContract<OrganizationDetailDto>.NotFound("Ese administrador no existe.");
            m.Status = "removed";
            m.EndedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            // Sin ninguna otra entidad que administre, pierde el rol.
            if (m.UserId is { } uid && !await context.OrganizationMembers.AnyAsync(x => x.UserId == uid && x.Role == "admin" && x.Status == "active", ct))
                await context.UserRoles.Where(r => r.UserId == uid && r.RolId == RoleIds.Entity).ExecuteDeleteAsync(ct);
            return await AdminGetAsync(id, ct);
        }

        // ── Administrador: inicio y miembros ─────────────────────────

        public async Task<ResponseContract<List<OrganizationSummaryDto>>> MineAsAdminAsync(Guid userId, CancellationToken ct = default)
        {
            var ids = await context.OrganizationMembers.AsNoTracking()
                .Where(m => m.UserId == userId && m.Role == "admin" && m.Status == "active")
                .Select(m => m.OrganizationId).Distinct().ToListAsync(ct);
            var orgs = await context.Organizations.AsNoTracking().Where(o => ids.Contains(o.OrganizationId)).OrderBy(o => o.Name).ToListAsync(ct);
            var list = new List<OrganizationSummaryDto>();
            foreach (var o in orgs)
            {
                var item = await SummaryAsync(o, ct);
                item.Logo = await LogoAsync(imageStore, o.Logo, ct);
                list.Add(item);
            }
            return ResponseContract<List<OrganizationSummaryDto>>.Ok(list);
        }

        public async Task<ResponseContract<OrgHomeDto>> HomeAsync(Guid userId, Guid orgId, CancellationToken ct = default)
        {
            var org = await AdministeredAsync(userId, orgId, ct);
            if (org == null) return ResponseContract<OrgHomeDto>.Forbidden("No administras esta entidad.");
            var athletes = await ActiveMemberIdsAsync(orgId, "athlete", ct);
            var teams = await TeamSummariesAsync(orgId, ct);
            var inTeams = await context.TeamsUsers.AsNoTracking()
                .Where(tu => tu.Status && tu.Team!.OrganizationId == orgId && athletes.Contains(tu.UserId))
                .Select(tu => tu.UserId).Distinct().CountAsync(ct);
            return ResponseContract<OrgHomeDto>.Ok(new OrgHomeDto
            {
                Organization = await SummaryAsync(org, ct),
                Kpis = (await PerformanceCoreAsync(orgId, athletes, 30, ct)).Kpis,
                Teams = teams,
                AthletesWithoutTeam = athletes.Count - inTeams,
                PendingInvitations = await context.OrganizationMembers.CountAsync(m => m.OrganizationId == orgId && m.Status == "invited", ct),
            });
        }

        public async Task<ResponseContract<List<OrgMemberDto>>> MembersAsync(Guid userId, Guid orgId, CancellationToken ct = default)
        {
            if (await AdministeredAsync(userId, orgId, ct) == null)
                return ResponseContract<List<OrgMemberDto>>.Forbidden("No administras esta entidad.");
            return await MembersCoreAsync(orgId, ct);
        }

        private async Task<ResponseContract<List<OrgMemberDto>>> MembersCoreAsync(Guid orgId, CancellationToken ct)
        {
            var rows = await context.OrganizationMembers.AsNoTracking()
                .Where(m => m.OrganizationId == orgId && Seated.Contains(m.Status))
                .OrderBy(m => m.Status).ThenBy(m => m.InvitedAt)
                .ToListAsync(ct);
            var userIds = rows.Where(r => r.UserId != null).Select(r => r.UserId!.Value).Distinct().ToList();
            var users = await context.Users.AsNoTracking().Where(u => userIds.Contains(u.UserId))
                .Select(u => new { u.UserId, u.FirstName, u.LastName, u.Email, u.Category })
                .ToDictionaryAsync(u => u.UserId, ct);
            var teamRows = await context.TeamsUsers.AsNoTracking()
                .Where(tu => tu.Status && tu.Team!.OrganizationId == orgId && userIds.Contains(tu.UserId))
                .Select(tu => new { tu.UserId, Name = tu.Team!.NameTeam })
                .ToListAsync(ct);
            var owned = await context.Teams.AsNoTracking()
                .Where(t => t.OrganizationId == orgId && t.Status != false && userIds.Contains(t.CoachId))
                .Select(t => new { UserId = t.CoachId, Name = t.NameTeam })
                .ToListAsync(ct);
            var teamsBy = teamRows.Concat(owned).GroupBy(t => t.UserId)
                .ToDictionary(g => g.Key, g => g.Select(x => x.Name ?? "—").Distinct().ToList());
            var teamNames = await context.Teams.AsNoTracking().Where(t => t.OrganizationId == orgId)
                .ToDictionaryAsync(t => t.TeamId, t => t.NameTeam ?? "—", ct);
            var granted = (await context.BiomedConsents.AsNoTracking()
                    .Where(c => c.OrganizationId == orgId && c.Status == "granted")
                    .Select(c => new { c.ProfessionalId, c.AthleteId })
                    .ToListAsync(ct))
                .GroupBy(c => c.ProfessionalId)
                .ToDictionary(g => g.Key, g => g.Select(c => c.AthleteId).ToList());
            var inScope = new Dictionary<Guid, List<Guid>>();
            foreach (var m in rows.Where(r => r.Role == "biomed" && r.Status == "active"))
                inScope[m.OrganizationMemberId] = await biomed.AthletesInScopeAsync(m, ct);

            return ResponseContract<List<OrgMemberDto>>.Ok(rows.Select(m =>
            {
                var u = m.UserId is { } id && users.TryGetValue(id, out var x) ? x : null;
                return new OrgMemberDto
                {
                    MemberId = m.OrganizationMemberId,
                    UserId = m.UserId,
                    Name = u == null ? (m.Email ?? "—") : (Name(u.FirstName, u.LastName) is { Length: > 0 } n ? n : u.Email ?? "—"),
                    Email = u?.Email ?? m.Email,
                    Role = m.Role,
                    Status = m.Status,
                    Category = m.Role == "athlete" ? u?.Category : null,
                    Teams = m.Role == "biomed"
                        ? ScopeIds(m.TeamScopeJson).Select(id => teamNames.TryGetValue(id, out var tn) ? tn : "—").ToList()
                        : m.UserId is { } uid && teamsBy.TryGetValue(uid, out var t) ? t : new(),
                    Specialty = m.Role == "biomed" ? m.Specialty ?? "physio" : null,
                    ScopeAllAthletes = m.Role == "biomed" ? ScopeIds(m.TeamScopeJson).Count == 0 : null,
                    AthletesInScope = inScope.TryGetValue(m.OrganizationMemberId, out var sc) ? sc.Count : null,
                    AthletesAuthorized = inScope.TryGetValue(m.OrganizationMemberId, out var sc2) && m.UserId is { } pro
                        ? (granted.TryGetValue(pro, out var g) ? g.Count(sc2.Contains) : 0)
                        : null,
                    InvitedAt = Utc(m.InvitedAt),
                    JoinedAt = Utc(m.JoinedAt),
                };
            }).ToList());
        }

        private static List<Guid> ScopeIds(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new();
            try { return JsonSerializer.Deserialize<List<Guid>>(json) ?? new(); }
            catch (JsonException) { return new(); }
        }

        /// <summary>
        /// ES: Atletas que salieron de la entidad (retirados o que se fueron) y hoy no son miembros. La
        /// entidad conserva su historial hasta la fecha de salida; lo posterior es solo del atleta.
        /// </summary>
        public async Task<ResponseContract<List<OrgMemberDto>>> FormerAthletesAsync(Guid userId, Guid orgId, CancellationToken ct = default)
        {
            if (await AdministeredAsync(userId, orgId, ct) == null)
                return ResponseContract<List<OrgMemberDto>>.Forbidden("No administras esta entidad.");
            var rows = await context.OrganizationMembers.AsNoTracking()
                .Where(m => m.OrganizationId == orgId && m.Role == "athlete" && m.UserId != null && m.EndedAt != null &&
                            (m.Status == "removed" || m.Status == "left"))
                .ToListAsync(ct);
            var current = await context.OrganizationMembers.AsNoTracking()
                .Where(m => m.OrganizationId == orgId && m.Role == "athlete" && m.UserId != null && Seated.Contains(m.Status))
                .Select(m => m.UserId!.Value).ToListAsync(ct);
            // Una fila por atleta: su última salida; quien volvió a la entidad no aparece aquí.
            var latest = rows.Where(r => !current.Contains(r.UserId!.Value))
                .GroupBy(r => r.UserId!.Value)
                .Select(g => g.OrderByDescending(r => r.EndedAt).First())
                .OrderByDescending(r => r.EndedAt)
                .ToList();
            var ids = latest.Select(r => r.UserId!.Value).ToList();
            var users = await context.Users.AsNoTracking().Where(u => ids.Contains(u.UserId))
                .Select(u => new { u.UserId, u.FirstName, u.LastName, u.Email, u.Category })
                .ToDictionaryAsync(u => u.UserId, ct);
            return ResponseContract<List<OrgMemberDto>>.Ok(latest.Select(m =>
            {
                var u = users.TryGetValue(m.UserId!.Value, out var x) ? x : null;
                return new OrgMemberDto
                {
                    MemberId = m.OrganizationMemberId,
                    UserId = m.UserId,
                    Name = u == null ? (m.Email ?? "—") : (Name(u.FirstName, u.LastName) is { Length: > 0 } n ? n : u.Email ?? "—"),
                    Email = u?.Email ?? m.Email,
                    Role = m.Role,
                    Status = m.Status,
                    Category = u?.Category,
                    InvitedAt = Utc(m.InvitedAt),
                    JoinedAt = Utc(m.JoinedAt),
                    EndedAt = Utc(m.EndedAt),
                };
            }).ToList());
        }

        public async Task<ResponseContract<OrgMemberDto>> InviteAsync(Guid userId, Guid orgId, InviteOrgMemberDto dto, CancellationToken ct = default)
        {
            var org = await AdministeredAsync(userId, orgId, ct);
            if (org == null) return ResponseContract<OrgMemberDto>.Forbidden("No administras esta entidad.");
            if (!IsCurrent(org))
                return ResponseContract<OrgMemberDto>.Invalid("El paquete de la entidad no está vigente. Escríbenos para renovarlo.");
            var role = (dto.Role ?? "").Trim().ToLowerInvariant();
            if (role is not ("coach" or "athlete" or "biomed"))
                return ResponseContract<OrgMemberDto>.Invalid("Elige si invitas a un entrenador, a un atleta o a alguien del equipo biomédico.");
            string? specialty = null;
            string? scopeJson = null;
            if (role == "biomed")
            {
                specialty = (dto.Specialty ?? "").Trim().ToLowerInvariant();
                if (!BiomedCatalog.Specialties.Contains(specialty))
                    return ResponseContract<OrgMemberDto>.Invalid("Elige la especialidad: fisioterapeuta, médico, preparador físico o psicólogo.");
                var scope = (dto.TeamIds ?? new()).Distinct().ToList();
                if (scope.Count > 0)
                {
                    var valid = await context.Teams.CountAsync(t => scope.Contains(t.TeamId) && t.OrganizationId == orgId && t.Status != false, ct);
                    if (valid != scope.Count) return ResponseContract<OrgMemberDto>.Invalid("Alguno de los equipos no es de la entidad.");
                    scopeJson = JsonSerializer.Serialize(scope);
                }
            }
            var email = CleanEmail(dto.Email);
            if (email == null) return ResponseContract<OrgMemberDto>.Invalid("Escribe un correo válido.");

            var seats = role switch { "coach" => org.CoachSeats, "biomed" => org.BiomedSeats, _ => org.AthleteSeats };
            var used = await context.OrganizationMembers.CountAsync(m => m.OrganizationId == orgId && m.Role == role && Seated.Contains(m.Status), ct);
            if (used >= seats)
                return ResponseContract<OrgMemberDto>.Conflict($"No quedan cupos de {RoleLabel(role)}. Libera uno o escríbenos para ampliar el paquete.");

            var user = await context.Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.Email != null && u.Email.ToLower() == email && u.DeletedAt == null, ct);
            // El equipo biomédico es aparte: un entrenador de la entidad también puede ser su preparador físico.
            if (await context.OrganizationMembers.AnyAsync(m => m.OrganizationId == orgId && m.Role != "admin" && Seated.Contains(m.Status) &&
                    (role == "biomed" ? m.Role == "biomed" : m.Role != "biomed") &&
                    (m.Email == email || (user != null && m.UserId == user.UserId)), ct))
                return ResponseContract<OrgMemberDto>.Conflict("Esa persona ya es miembro o tiene una invitación pendiente.");
            if (user != null && RequiredRoleId(role) is { } roleId &&
                !await context.UserRoles.AnyAsync(r => r.UserId == user.UserId && r.RolId == roleId, ct))
                return ResponseContract<OrgMemberDto>.Invalid($"Esa cuenta no es de {RoleLabel(role)}. Invítala con el rol que tiene en la app.");
            if (role != "biomed" && dto.TeamId is { } teamId && !await context.Teams.AnyAsync(t => t.TeamId == teamId && t.OrganizationId == orgId && t.Status != false, ct))
                return ResponseContract<OrgMemberDto>.Invalid("Ese equipo no es de la entidad.");

            var member = new OrganizationMember
            {
                OrganizationMemberId = Guid.NewGuid(),
                OrganizationId = orgId,
                UserId = user?.UserId,
                Email = email,
                Role = role,
                Status = "invited",
                TeamId = role == "biomed" ? null : dto.TeamId,
                Specialty = specialty,
                TeamScopeJson = scopeJson,
                InvitedById = userId,
                InvitedAt = DateTime.UtcNow,
            };
            context.OrganizationMembers.Add(member);
            await context.SaveChangesAsync(ct);
            await SendInvitationAsync(org, member, user, userId, ct);

            return ResponseContract<OrgMemberDto>.Created(new OrgMemberDto
            {
                MemberId = member.OrganizationMemberId,
                UserId = member.UserId,
                Name = user == null ? email : Name(user.FirstName, user.LastName),
                Email = email,
                Role = role,
                Status = "invited",
                Specialty = specialty,
                InvitedAt = Utc(member.InvitedAt),
            }, "Invitación enviada");
        }

        private async Task SendInvitationAsync(Organization org, OrganizationMember member, User? user, Guid inviterId, CancellationToken ct)
        {
            var inviter = await context.Users.AsNoTracking().Where(u => u.UserId == inviterId)
                .Select(u => (u.FirstName + " " + u.LastName).Trim()).FirstOrDefaultAsync(ct);
            if (member.Role == "biomed")
                await mail.BiomedInvitationAsync(member.Email!, user?.FirstName, org.Name, BiomedCatalog.SpecialtyLabel(member.Specialty),
                    inviter, BiomedRegisterLink(member.Email!), user != null, WebLink());
            else
                await mail.OrganizationInvitationAsync(member.Email!, user?.FirstName, org.Name, RoleLabel(member.Role), inviter, WebLink(), user != null);
            if (user != null)
                await notifier.NotifyAsync(user.UserId, inviterId, NotificationKinds.Team,
                    $"{org.Name} te invita",
                    member.Role == "biomed"
                        ? $"Te invitaron al equipo biomédico como {BiomedCatalog.SpecialtyLabel(member.Specialty)}. Al aceptar podrás acompañar la salud de los atletas que te autoricen."
                        : $"Te invitaron como {RoleLabel(member.Role)}. Al aceptar usas su plan y la entidad podrá ver tu rendimiento.",
                    member.OrganizationMemberId, ct, TargetInvitation);
        }

        public async Task<ResponseContract<bool>> ResendAsync(Guid userId, Guid orgId, Guid memberId, CancellationToken ct = default)
        {
            var org = await AdministeredAsync(userId, orgId, ct);
            if (org == null) return ResponseContract<bool>.Forbidden("No administras esta entidad.");
            var m = await context.OrganizationMembers.FirstOrDefaultAsync(x => x.OrganizationMemberId == memberId && x.OrganizationId == orgId && x.Status == "invited", ct);
            if (m == null) return ResponseContract<bool>.NotFound("La invitación ya no está pendiente.");
            var user = await context.Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.DeletedAt == null && (u.UserId == m.UserId || (u.Email != null && u.Email.ToLower() == m.Email)), ct);
            await SendInvitationAsync(org, m, user, userId, ct);
            return ResponseContract<bool>.Ok(true, "Invitación reenviada");
        }

        public async Task<ResponseContract<bool>> RemoveMemberAsync(Guid userId, Guid orgId, Guid memberId, CancellationToken ct = default)
        {
            var org = await AdministeredAsync(userId, orgId, ct);
            if (org == null) return ResponseContract<bool>.Forbidden("No administras esta entidad.");
            var m = await context.OrganizationMembers.FirstOrDefaultAsync(x =>
                x.OrganizationMemberId == memberId && x.OrganizationId == orgId && x.Role != "admin" && Seated.Contains(x.Status), ct);
            if (m == null) return ResponseContract<bool>.NotFound("Ese miembro no existe.");
            var wasActive = m.Status == "active";
            m.Status = wasActive ? "removed" : "cancelled";
            m.EndedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            if (wasActive && m.UserId is { } uid)
            {
                await DetachFromTeamsAsync(org, uid, m.Role, userId, ct);
                if (m.Role == "biomed") await DropBiomedRoleIfLastAsync(uid, ct);
                await notifier.NotifyAsync(uid, userId, NotificationKinds.Team,
                    $"Ya no eres parte de {org.Name}",
                    "Tus entrenamientos, evaluaciones y demás datos siguen siendo tuyos. La entidad conserva solo lo registrado hasta hoy. Si usabas el plan de la entidad, vuelves a tu plan propio.",
                    org.OrganizationId, ct);
            }
            return ResponseContract<bool>.Ok(true, wasActive ? "Miembro retirado: su cupo quedó libre" : "Invitación cancelada");
        }

        /// <summary>ES: Al salir de la entidad: deja sus equipos (atleta) o deja de estar a cargo de ellos (entrenador).</summary>
        private async Task DetachFromTeamsAsync(Organization org, Guid memberUserId, string role, Guid fallbackOwnerId, CancellationToken ct)
        {
            // El equipo biomédico no hace parte de los equipos (un entrenador que también lo sea los conserva).
            if (role == "biomed") return;
            var teamIds = await context.Teams.Where(t => t.OrganizationId == org.OrganizationId).Select(t => t.TeamId).ToListAsync(ct);
            var rows = await context.TeamsUsers.Where(tu => tu.UserId == memberUserId && tu.Status && teamIds.Contains(tu.TeamId)).ToListAsync(ct);
            foreach (var r in rows) r.Status = false;
            if (role == "coach")
            {
                // Los equipos que tenía a cargo quedan sin entrenador (a nombre de un administrador).
                var owner = await context.OrganizationMembers.AsNoTracking()
                    .Where(x => x.OrganizationId == org.OrganizationId && x.Role == "admin" && x.Status == "active" && x.UserId != null)
                    .Select(x => x.UserId!.Value).FirstOrDefaultAsync(ct);
                var ownerId = owner == Guid.Empty ? fallbackOwnerId : owner;
                var teams = await context.Teams.Where(t => t.OrganizationId == org.OrganizationId && t.CoachId == memberUserId).ToListAsync(ct);
                foreach (var t in teams) { t.CoachId = ownerId; t.UpdatedAt = DateTime.UtcNow; }
            }
            await context.SaveChangesAsync(ct);
            if (role == "athlete") await ActiveMacroTransfer.TryAsync(context, memberUserId, ct);
        }

        // ── Entrenadores y atletas ───────────────────────────────────

        public async Task<ResponseContract<MyOrganizationsDto>> MyOrganizationsAsync(Guid userId, CancellationToken ct = default)
        {
            var user = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == userId, ct);
            if (user == null) return ResponseContract<MyOrganizationsDto>.NotFound("Usuario no encontrado.");
            var email = user.Email?.ToLowerInvariant();
            var rows = await context.OrganizationMembers.AsNoTracking()
                .Where(m => m.Role != "admin" &&
                            ((m.Status == "invited" && (m.UserId == userId || (email != null && m.Email == email))) ||
                             (m.Status == "active" && m.UserId == userId)))
                .Join(context.Organizations, m => m.OrganizationId, o => o.OrganizationId, (m, o) => new { m, o })
                .ToListAsync(ct);
            var roles = await context.UserRoles.AsNoTracking().Where(r => r.UserId == userId).Select(r => r.RolId).ToListAsync(ct);
            var dto = new MyOrganizationsDto();
            foreach (var r in rows.OrderByDescending(x => x.m.InvitedAt))
            {
                var item = new MyOrgMembershipDto
                {
                    MemberId = r.m.OrganizationMemberId,
                    OrganizationId = r.o.OrganizationId,
                    OrganizationName = r.o.Name,
                    Kind = r.o.Kind,
                    Role = r.m.Role,
                    Status = r.m.Status,
                    InvitedAt = Utc(r.m.InvitedAt),
                    JoinedAt = Utc(r.m.JoinedAt),
                    OrganizationLogo = await LogoAsync(imageStore, r.o.Logo, ct),
                    OrganizationDescription = r.o.Description,
                    InvitedBy = r.m.InvitedById is { } by
                        ? await context.Users.AsNoTracking().Where(u => u.UserId == by).Select(u => (u.FirstName + " " + u.LastName).Trim()).FirstOrDefaultAsync(ct)
                        : null,
                    TeamName = r.m.TeamId is { } tid
                        ? await context.Teams.AsNoTracking().Where(t => t.TeamId == tid).Select(t => t.NameTeam).FirstOrDefaultAsync(ct)
                        : null,
                    Specialty = r.m.Specialty,
                    PlanName = r.m.Role != "biomed" && r.o.SubscriptionTypeId is { } pid && IsCurrent(r.o)
                        ? await context.SubscriptionTypes.AsNoTracking().Where(t => t.SubscriptionTypeId == pid).Select(t => t.Name).FirstOrDefaultAsync(ct)
                        : null,
                };
                if (r.m.Status == "invited")
                {
                    if (RequiredRoleId(r.m.Role) is { } roleId && !roles.Contains(roleId))
                        item.CannotAcceptReason = $"La invitación es para una cuenta de {RoleLabel(r.m.Role)} y la tuya no lo es.";
                    else if (!IsCurrent(r.o))
                        item.CannotAcceptReason = "El paquete de la entidad no está vigente.";
                    dto.Invitations.Add(item);
                }
                else dto.Memberships.Add(item);
            }
            return ResponseContract<MyOrganizationsDto>.Ok(dto);
        }

        private async Task<OrganizationMember?> MyInvitationAsync(Guid userId, Guid memberId, CancellationToken ct)
        {
            var email = await context.Users.AsNoTracking().Where(u => u.UserId == userId).Select(u => u.Email).FirstOrDefaultAsync(ct);
            var e = email?.ToLowerInvariant();
            return await context.OrganizationMembers.FirstOrDefaultAsync(m =>
                m.OrganizationMemberId == memberId && m.Status == "invited" && m.Role != "admin" &&
                (m.UserId == userId || (e != null && m.Email == e)), ct);
        }

        public async Task<ResponseContract<MyOrganizationsDto>> AcceptAsync(Guid userId, Guid memberId, CancellationToken ct = default)
        {
            var m = await MyInvitationAsync(userId, memberId, ct);
            if (m == null) return ResponseContract<MyOrganizationsDto>.NotFound("La invitación ya no está disponible.");
            var org = await context.Organizations.FirstAsync(o => o.OrganizationId == m.OrganizationId, ct);
            if (!IsCurrent(org)) return ResponseContract<MyOrganizationsDto>.Invalid("El paquete de la entidad no está vigente.");
            if (RequiredRoleId(m.Role) is { } roleId && !await context.UserRoles.AnyAsync(r => r.UserId == userId && r.RolId == roleId, ct))
                return ResponseContract<MyOrganizationsDto>.Invalid($"La invitación es para una cuenta de {RoleLabel(m.Role)}.");
            if (await context.OrganizationMembers.AnyAsync(x => x.OrganizationId == org.OrganizationId && x.UserId == userId &&
                    x.Role == m.Role && x.Status == "active", ct))
            {
                m.Status = "cancelled";
                await context.SaveChangesAsync(ct);
                return await MyOrganizationsAsync(userId, ct);
            }

            m.UserId = userId;
            m.Status = "active";
            m.JoinedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            if (m.Role == "biomed")
            {
                // Recibe el rol de la app con la interfaz del equipo biomédico y se pide permiso a los atletas.
                if (!await context.UserRoles.AnyAsync(r => r.UserId == userId && r.RolId == RoleIds.Biomedical, ct))
                {
                    context.UserRoles.Add(new UserRol { Id = Guid.NewGuid(), UserId = userId, RolId = RoleIds.Biomedical, DateCreation = DateTime.UtcNow });
                    await context.SaveChangesAsync(ct);
                }
                await biomed.NotifyAthletesOfProfessionalAsync(m, org.Name, ct);
                var who = await context.Users.AsNoTracking().Where(u => u.UserId == userId)
                    .Select(u => (u.FirstName + " " + u.LastName).Trim()).FirstOrDefaultAsync(ct);
                if (m.InvitedById is { } by)
                    await notifier.NotifyAsync(by, userId, NotificationKinds.Team, $"{who} aceptó la invitación",
                        $"Ya es parte del equipo biomédico de {org.Name}.", org.OrganizationId, ct, TargetHome);
                return await MyOrganizationsAsync(userId, ct);
            }
            await VerifyByOrganizationAsync(userId, m.InvitedById ?? userId, m.Role, org, ct);

            // Entra al equipo elegido en la invitación.
            if (m.TeamId is { } teamId)
            {
                var team = await context.Teams.FirstOrDefaultAsync(t => t.TeamId == teamId && t.OrganizationId == org.OrganizationId && t.Status != false, ct);
                if (team != null)
                {
                    var coaches = await ActiveMemberIdsAsync(org.OrganizationId, "coach", ct);
                    if (m.Role == "coach" && !coaches.Where(c => c != userId).Contains(team.CoachId))
                    {
                        team.CoachId = userId;
                        team.UpdatedAt = DateTime.UtcNow;
                        await context.SaveChangesAsync(ct);
                    }
                    else await JoinTeamAsync(teamId, userId, ct);
                }
            }

            if (m.Role == "athlete" && await context.OrganizationMembers.AnyAsync(x =>
                    x.OrganizationId == org.OrganizationId && x.Role == "biomed" && x.Status == "active", ct))
                await notifier.NotifyAsync(userId, m.InvitedById ?? userId, NotificationKinds.Team,
                    $"El equipo biomédico de {org.Name}",
                    "Sus profesionales quieren acompañar tu salud. Decide a quién autorizas para ver tu bienestar y llevar tu historia clínica.",
                    org.OrganizationId, ct, BiomedService.TargetConsent);

            var me = await context.Users.AsNoTracking().Where(u => u.UserId == userId)
                .Select(u => (u.FirstName + " " + u.LastName).Trim()).FirstOrDefaultAsync(ct);
            if (m.InvitedById is { } inviter)
                await notifier.NotifyAsync(inviter, userId, NotificationKinds.Team,
                    $"{me} aceptó la invitación",
                    $"Ya es {RoleLabel(m.Role)} de {org.Name}.", org.OrganizationId, ct, TargetHome);
            return await MyOrganizationsAsync(userId, ct);
        }

        public async Task<ResponseContract<MyOrganizationsDto>> DeclineAsync(Guid userId, Guid memberId, CancellationToken ct = default)
        {
            var m = await MyInvitationAsync(userId, memberId, ct);
            if (m == null) return ResponseContract<MyOrganizationsDto>.NotFound("La invitación ya no está disponible.");
            m.Status = "declined";
            m.UserId = userId;
            m.EndedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            return await MyOrganizationsAsync(userId, ct);
        }

        public async Task<ResponseContract<MyOrganizationsDto>> LeaveAsync(Guid userId, Guid orgId, CancellationToken ct = default)
        {
            var rows = await context.OrganizationMembers
                .Where(m => m.OrganizationId == orgId && m.UserId == userId && m.Role != "admin" && m.Status == "active")
                .ToListAsync(ct);
            if (rows.Count == 0) return ResponseContract<MyOrganizationsDto>.NotFound("No eres miembro de esa entidad.");
            var org = await context.Organizations.FirstAsync(o => o.OrganizationId == orgId, ct);
            foreach (var m in rows) { m.Status = "left"; m.EndedAt = DateTime.UtcNow; }
            await context.SaveChangesAsync(ct);
            foreach (var m in rows) await DetachFromTeamsAsync(org, userId, m.Role, userId, ct);
            if (rows.Any(m => m.Role == "biomed")) await DropBiomedRoleIfLastAsync(userId, ct);

            var me = await context.Users.AsNoTracking().Where(u => u.UserId == userId)
                .Select(u => (u.FirstName + " " + u.LastName).Trim()).FirstOrDefaultAsync(ct);
            var admins = await context.OrganizationMembers.AsNoTracking()
                .Where(x => x.OrganizationId == orgId && x.Role == "admin" && x.Status == "active" && x.UserId != null)
                .Select(x => x.UserId!.Value).ToListAsync(ct);
            foreach (var a in admins)
                await notifier.NotifyAsync(a, userId, NotificationKinds.Team, $"{me} salió de {org.Name}",
                    "Su cupo quedó libre.", orgId, ct, TargetHome);
            return await MyOrganizationsAsync(userId, ct);
        }

        /// <summary>
        /// ES: Quien entra a una entidad (invitado por ella, con o sin cuenta previa) queda con el perfil
        /// verificado: la entidad responde por su identidad y su rol. No toca a quien ya estaba verificado.
        /// Como en la verificación del back office, la insignia se pierde si luego cambia nombre,
        /// documento o categoría.
        /// </summary>
        private async Task VerifyByOrganizationAsync(Guid userId, Guid senderId, string role, Organization org, CancellationToken ct)
        {
            var label = role == "coach" ? "Entrenador" : "Atleta";
            var summary = $"{label} · Avalado por {org.Name}";
            if (summary.Length > 200) summary = summary[..200];
            var user = await context.Users.FirstOrDefaultAsync(u => u.UserId == userId, ct);
            if (user == null || user.VerifiedAt != null) return;
            user.VerifiedAt = DateTime.UtcNow;
            user.VerifiedRole = role == "coach" ? "entrenador" : "atleta";
            user.VerifiedSummary = summary;
            await context.SaveChangesAsync(ct);
            await notifier.NotifyAsync(userId, senderId, NotificationKinds.General,
                "¡Tu perfil está verificado!",
                $"{org.Name} avaló tu perfil. Ya aparece la insignia de verificado junto a tu nombre.",
                org.OrganizationId, ct, "verification");
        }

        public async Task<bool> HasPendingBiomedInvitationAsync(string? email, CancellationToken ct = default)
        {
            var e = CleanEmail(email);
            return e != null && await context.OrganizationMembers.AnyAsync(m =>
                m.Role == "biomed" && m.Status == "invited" && m.Email == e, ct);
        }

        public async Task<int> ClaimBiomedInvitationsAsync(string? email, CancellationToken ct = default)
        {
            var e = CleanEmail(email);
            if (e == null) return 0;
            var user = await context.Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.Email != null && u.Email.ToLower() == e && u.DeletedAt == null, ct);
            if (user == null) return 0;
            var pending = await context.OrganizationMembers.AsNoTracking()
                .Where(m => m.Role == "biomed" && m.Status == "invited" && (m.Email == e || m.UserId == user.UserId))
                .Select(m => m.OrganizationMemberId)
                .ToListAsync(ct);
            var accepted = 0;
            foreach (var id in pending)
            {
                var r = await AcceptAsync(user.UserId, id, ct);
                if (r.Success) accepted++;
            }
            return accepted;
        }

        /// <summary>ES: Sin otra membresía activa en un equipo biomédico, la cuenta pierde ese rol de la app.</summary>
        private async Task DropBiomedRoleIfLastAsync(Guid userId, CancellationToken ct)
        {
            if (await context.OrganizationMembers.AnyAsync(x => x.UserId == userId && x.Role == "biomed" && x.Status == "active", ct)) return;
            await context.UserRoles.Where(r => r.UserId == userId && r.RolId == RoleIds.Biomedical).ExecuteDeleteAsync(ct);
        }

        private async Task JoinTeamAsync(Guid teamId, Guid userId, CancellationToken ct)
        {
            var previous = await context.TeamsUsers.IgnoreQueryFilters().FirstOrDefaultAsync(tu => tu.TeamId == teamId && tu.UserId == userId, ct);
            if (previous != null)
            {
                if (previous.Status) return;
                previous.Status = true;
                previous.DateCreation = DateTime.Now;
            }
            else context.TeamsUsers.Add(new TeamUser { IdTeamUser = Guid.NewGuid(), TeamId = teamId, UserId = userId, Status = true, DateCreation = DateTime.Now });
            await context.SaveChangesAsync(ct);
            await ActiveMacroTransfer.TryAsync(context, userId, ct);
        }
    }
}
