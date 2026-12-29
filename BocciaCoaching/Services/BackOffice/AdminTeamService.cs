using BocciaCoaching.Data;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.BackOffice
{
    /// <summary>ES: Back office — equipos de toda la aplicación: buscar, ver integrantes y corregir problemas.</summary>
    public class AdminTeamQuery : PageQuery
    {
        /// <summary>Busca en el nombre del equipo y el nombre o correo del entrenador.</summary>
        public string? Search { get; set; }

        /// <summary>true = solo activos; false = solo desactivados; null = todos.</summary>
        public bool? Active { get; set; }

        /// <summary>Solo los equipos de una entidad.</summary>
        public Guid? OrganizationId { get; set; }

        /// <summary>true = solo equipos de entidades; false = solo equipos propios de entrenadores.</summary>
        public bool? OfOrganizations { get; set; }
    }

    public class AdminTeamSummaryDto
    {
        public Guid TeamId { get; set; }
        public string Name { get; set; } = string.Empty;
        public Guid CoachId { get; set; }
        public string CoachName { get; set; } = string.Empty;
        public string? CoachEmail { get; set; }
        public int MemberCount { get; set; }
        public Guid? OrganizationId { get; set; }
        public string? OrganizationName { get; set; }
        public string? Place { get; set; }
        public bool Active { get; set; }
        public bool HasImage { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public sealed class AdminTeamMemberDto
    {
        public Guid UserId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Email { get; set; }
        /// <summary>ES: coach | athlete.</summary>
        public string Role { get; set; } = "athlete";
        public string? Category { get; set; }
        public bool AccountActive { get; set; }
    }

    public sealed class AdminTeamDetailDto : AdminTeamSummaryDto
    {
        public string? Description { get; set; }
        public List<string> Categories { get; set; } = new();
        public List<AdminTeamMemberDto> Members { get; set; } = new();
        public DateTime? UpdatedAt { get; set; }
    }

    public sealed class AdminSaveTeamDto
    {
        public string? Name { get; set; }
        /// <summary>ES: Quita la imagen del equipo (nombres o fotos inapropiados).</summary>
        public bool RemoveImage { get; set; }
    }

    public sealed class AdminTeamStatusDto
    {
        public bool Active { get; set; }
    }

    public sealed class AdminTeamCoachDto
    {
        public Guid CoachUserId { get; set; }
    }

    public interface IAdminTeamService
    {
        Task<ResponseContract<PagedResult<AdminTeamSummaryDto>>> SearchAsync(AdminTeamQuery query, CancellationToken ct = default);
        Task<ResponseContract<AdminTeamDetailDto>> GetAsync(Guid teamId, CancellationToken ct = default);
        Task<ResponseContract<AdminTeamDetailDto>> UpdateAsync(Guid actorId, Guid teamId, AdminSaveTeamDto dto, CancellationToken ct = default);
        Task<ResponseContract<AdminTeamDetailDto>> SetStatusAsync(Guid teamId, AdminTeamStatusDto dto, CancellationToken ct = default);
        Task<ResponseContract<AdminTeamDetailDto>> ReassignCoachAsync(Guid actorId, Guid teamId, AdminTeamCoachDto dto, CancellationToken ct = default);
    }

    public sealed class AdminTeamService(ApplicationDbContext context, INotifier notifier, ImageStore? imageStore = null) : IAdminTeamService
    {
        public async Task<ResponseContract<PagedResult<AdminTeamSummaryDto>>> SearchAsync(AdminTeamQuery query, CancellationToken ct = default)
        {
            var rows = context.Teams.AsNoTracking().Select(t => new
            {
                t.TeamId,
                Name = t.NameTeam,
                t.CoachId,
                CoachFirst = context.Users.Where(u => u.UserId == t.CoachId).Select(u => u.FirstName).FirstOrDefault(),
                CoachLast = context.Users.Where(u => u.UserId == t.CoachId).Select(u => u.LastName).FirstOrDefault(),
                CoachEmail = context.Users.Where(u => u.UserId == t.CoachId).Select(u => u.Email).FirstOrDefault(),
                MemberCount = context.TeamsUsers.Count(tu => tu.TeamId == t.TeamId && tu.Status),
                t.OrganizationId,
                OrganizationName = context.Organizations.Where(o => o.OrganizationId == t.OrganizationId).Select(o => o.Name).FirstOrDefault(),
                t.Country,
                t.City,
                t.CountryCode,
                t.Status,
                HasImage = t.Image != null && t.Image != "",
                t.CreatedAt,
            });

            if (query.Active is { } active) rows = active ? rows.Where(r => r.Status != false) : rows.Where(r => r.Status == false);
            if (query.OrganizationId is { } orgId) rows = rows.Where(r => r.OrganizationId == orgId);
            if (query.OfOrganizations is { } ofOrg) rows = ofOrg ? rows.Where(r => r.OrganizationId != null) : rows.Where(r => r.OrganizationId == null);
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var s = query.Search.Trim();
                rows = rows.Where(r => (r.Name ?? "").Contains(s) ||
                                       ((r.CoachFirst ?? "") + " " + (r.CoachLast ?? "")).Contains(s) ||
                                       (r.CoachEmail ?? "").Contains(s) ||
                                       (r.OrganizationName ?? "").Contains(s));
            }

            var page = Math.Max(1, query.Page);
            var size = Math.Clamp(query.PageSize, 1, 100);
            var total = await rows.CountAsync(ct);
            var items = await rows.OrderBy(r => r.Name).Skip((page - 1) * size).Take(size).ToListAsync(ct);
            return ResponseContract<PagedResult<AdminTeamSummaryDto>>.Ok(new PagedResult<AdminTeamSummaryDto>
            {
                Page = page,
                PageSize = size,
                TotalItems = total,
                Items = items.Select(r => new AdminTeamSummaryDto
                {
                    TeamId = r.TeamId,
                    Name = r.Name ?? "—",
                    CoachId = r.CoachId,
                    CoachName = Name(r.CoachFirst, r.CoachLast, r.CoachEmail),
                    CoachEmail = r.CoachEmail,
                    MemberCount = r.MemberCount,
                    OrganizationId = r.OrganizationId,
                    OrganizationName = r.OrganizationName,
                    Place = Place(r.City, r.Country, r.CountryCode),
                    Active = r.Status != false,
                    HasImage = r.HasImage,
                    CreatedAt = DateTime.SpecifyKind(r.CreatedAt, DateTimeKind.Utc),
                }).ToList(),
            });
        }

        public async Task<ResponseContract<AdminTeamDetailDto>> GetAsync(Guid teamId, CancellationToken ct = default)
        {
            var t = await context.Teams.AsNoTracking().FirstOrDefaultAsync(x => x.TeamId == teamId, ct);
            if (t == null) return ResponseContract<AdminTeamDetailDto>.NotFound("El equipo no existe.");

            var memberRows = await context.TeamsUsers.AsNoTracking()
                .Where(tu => tu.TeamId == teamId && tu.Status)
                .Select(tu => tu.UserId).ToListAsync(ct);
            var ids = memberRows.Append(t.CoachId).Distinct().ToList();
            var users = await context.Users.AsNoTracking().Where(u => ids.Contains(u.UserId))
                .Select(u => new
                {
                    u.UserId, u.FirstName, u.LastName, u.Email, u.Category, u.Status,
                    IsCoach = u.UserRoles!.Any(r => r.RolId == RoleIds.Coach),
                })
                .ToListAsync(ct);
            var byId = users.ToDictionary(u => u.UserId);

            var coach = byId.TryGetValue(t.CoachId, out var c) ? c : null;
            var detail = new AdminTeamDetailDto
            {
                TeamId = t.TeamId,
                Name = t.NameTeam ?? "—",
                Description = t.Description,
                CoachId = t.CoachId,
                CoachName = Name(coach?.FirstName, coach?.LastName, coach?.Email),
                CoachEmail = coach?.Email,
                MemberCount = memberRows.Count,
                OrganizationId = t.OrganizationId,
                OrganizationName = t.OrganizationId == null
                    ? null
                    : await context.Organizations.AsNoTracking().Where(o => o.OrganizationId == t.OrganizationId)
                        .Select(o => o.Name).FirstOrDefaultAsync(ct),
                Place = Place(t.City, t.Country, t.CountryCode),
                Active = t.Status != false,
                HasImage = !string.IsNullOrEmpty(t.Image),
                CreatedAt = DateTime.SpecifyKind(t.CreatedAt, DateTimeKind.Utc),
                UpdatedAt = t.UpdatedAt is { } u2 ? DateTime.SpecifyKind(u2, DateTimeKind.Utc) : null,
                Categories = Categories(t),
                Members = memberRows
                    .Where(byId.ContainsKey)
                    .Select(id => byId[id])
                    .Select(u => new AdminTeamMemberDto
                    {
                        UserId = u.UserId,
                        Name = Name(u.FirstName, u.LastName, u.Email),
                        Email = u.Email,
                        Role = u.IsCoach ? "coach" : "athlete",
                        Category = u.Category,
                        AccountActive = u.Status != false,
                    })
                    .OrderBy(m => m.Role == "coach" ? 0 : 1).ThenBy(m => m.Name)
                    .ToList(),
            };
            return ResponseContract<AdminTeamDetailDto>.Ok(detail);
        }

        public async Task<ResponseContract<AdminTeamDetailDto>> UpdateAsync(Guid actorId, Guid teamId, AdminSaveTeamDto dto, CancellationToken ct = default)
        {
            var t = await context.Teams.FirstOrDefaultAsync(x => x.TeamId == teamId, ct);
            if (t == null) return ResponseContract<AdminTeamDetailDto>.NotFound("El equipo no existe.");
            var previousImage = t.Image;
            var changed = new List<string>();
            if (!string.IsNullOrWhiteSpace(dto.Name) && dto.Name.Trim() != t.NameTeam)
            {
                var name = dto.Name.Trim();
                if (name.Length is < 3 or > 100)
                    return ResponseContract<AdminTeamDetailDto>.Invalid("El nombre debe tener entre 3 y 100 caracteres.");
                t.NameTeam = name;
                changed.Add("el nombre");
            }
            if (dto.RemoveImage && !string.IsNullOrEmpty(t.Image))
            {
                t.Image = null;
                changed.Add("la imagen");
            }
            if (changed.Count == 0) return await GetAsync(teamId, ct);
            t.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            if (imageStore != null && t.Image == null) await imageStore.DeleteAsync(previousImage);
            await notifier.NotifyAsync(t.CoachId, actorId, NotificationKinds.Team,
                $"El equipo de soporte ajustó {changed[0]} de tu equipo",
                $"Se cambió {string.Join(" y ", changed)} de \"{t.NameTeam}\" por las normas de la comunidad. Escríbenos por PQRS si tienes dudas.",
                t.TeamId, ct);
            return await GetAsync(teamId, ct);
        }

        public async Task<ResponseContract<AdminTeamDetailDto>> SetStatusAsync(Guid teamId, AdminTeamStatusDto dto, CancellationToken ct = default)
        {
            var t = await context.Teams.FirstOrDefaultAsync(x => x.TeamId == teamId, ct);
            if (t == null) return ResponseContract<AdminTeamDetailDto>.NotFound("El equipo no existe.");
            t.Status = dto.Active;
            t.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            return await GetAsync(teamId, ct);
        }

        public async Task<ResponseContract<AdminTeamDetailDto>> ReassignCoachAsync(Guid actorId, Guid teamId, AdminTeamCoachDto dto, CancellationToken ct = default)
        {
            var t = await context.Teams.FirstOrDefaultAsync(x => x.TeamId == teamId, ct);
            if (t == null) return ResponseContract<AdminTeamDetailDto>.NotFound("El equipo no existe.");
            if (dto.CoachUserId == t.CoachId) return await GetAsync(teamId, ct);
            var target = await context.Users.AsNoTracking()
                .Where(u => u.UserId == dto.CoachUserId)
                .Select(u => new { u.UserId, u.Status, IsCoach = u.UserRoles!.Any(r => r.RolId == RoleIds.Coach) })
                .FirstOrDefaultAsync(ct);
            if (target == null) return ResponseContract<AdminTeamDetailDto>.NotFound("Esa cuenta no existe.");
            if (!target.IsCoach) return ResponseContract<AdminTeamDetailDto>.Invalid("Esa cuenta no tiene el rol de entrenador.");
            if (target.Status == false) return ResponseContract<AdminTeamDetailDto>.Invalid("Esa cuenta está bloqueada.");

            t.CoachId = dto.CoachUserId;
            t.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            await notifier.NotifyAsync(dto.CoachUserId, actorId, NotificationKinds.Team,
                "Ahora eres el responsable de un equipo",
                $"El equipo de soporte te puso a cargo de \"{t.NameTeam}\".", t.TeamId, ct);
            return await GetAsync(teamId, ct);
        }

        private static string Name(string? first, string? last, string? email) =>
            $"{first} {last}".Trim() is { Length: > 0 } n ? n : email ?? "—";

        private static string? Place(string? city, string? country, string? countryCode)
        {
            var parts = new[] { city, country ?? countryCode }.Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
            return parts.Count == 0 ? null : string.Join(", ", parts);
        }

        private static List<string> Categories(Models.Entities.Team t)
        {
            var list = new List<string>();
            if (t.Bc1 == true) list.Add("BC1");
            if (t.Bc2 == true) list.Add("BC2");
            if (t.Bc3 == true) list.Add("BC3");
            if (t.Bc4 == true) list.Add("BC4");
            if (t.Pairs == true) list.Add("Parejas");
            if (t.Teams == true) list.Add("Equipos");
            return list;
        }
    }
}
