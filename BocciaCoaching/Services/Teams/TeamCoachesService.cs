using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.TeamCoaches
{
    public sealed class TeamCoachDto
    {
        public Guid UserId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string? Image { get; set; }

        /// <summary>ES: Responsable del equipo (lo creó): invita y quita entrenadores.</summary>
        public bool IsOwner { get; set; }

        /// <summary>ES: Desde cuándo es entrenador del equipo (null para el responsable).</summary>
        public DateTime? Since { get; set; }
    }

    public sealed class TeamCoachesDto
    {
        public Guid TeamId { get; set; }
        public string TeamName { get; set; } = string.Empty;
        public int AthleteCount { get; set; }

        /// <summary>ES: Quien consulta es el responsable (puede invitar y quitar entrenadores).</summary>
        public bool CanManage { get; set; }

        public List<TeamCoachDto> Coaches { get; set; } = new();
    }

    public interface ITeamCoachesService
    {
        Task<ResponseContract<TeamCoachesDto>> ListAsync(Guid me, Guid teamId, CancellationToken ct = default);
        Task<ResponseContract<bool>> RemoveAsync(Guid me, Guid teamId, Guid coachId, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Entrenadores de un equipo: el responsable (Team.CoachId) y los entrenadores que aceptaron una
    /// invitación (TeamUser activo con rol de entrenador). El responsable quita entrenadores; un entrenador
    /// invitado puede salir del equipo.
    /// </summary>
    public sealed class TeamCoachesService(ApplicationDbContext context, INotifier notifier) : ITeamCoachesService
    {
        public async Task<ResponseContract<TeamCoachesDto>> ListAsync(Guid me, Guid teamId, CancellationToken ct = default)
        {
            var team = await context.Teams.AsNoTracking()
                .Where(t => t.TeamId == teamId && t.Status != false)
                .Select(t => new { t.TeamId, t.NameTeam, t.CoachId })
                .FirstOrDefaultAsync(ct);
            if (team is null) return ResponseContract<TeamCoachesDto>.NotFound("El equipo no existe.");

            var members = await context.TeamsUsers.AsNoTracking()
                .Where(tu => tu.TeamId == teamId && tu.Status)
                .Select(tu => new
                {
                    tu.UserId,
                    tu.DateCreation,
                    IsCoach = tu.User!.UserRoles!.Any(r => r.RolId == RoleIds.Coach),
                })
                .ToListAsync(ct);
            var coachIds = members.Where(m => m.IsCoach && m.UserId != team.CoachId).Select(m => m.UserId).ToList();
            if (me != team.CoachId && !coachIds.Contains(me))
                return ResponseContract<TeamCoachesDto>.Forbidden("Solo los entrenadores del equipo ven esta información.");

            var ids = coachIds.Append(team.CoachId).ToList();
            var people = await context.Users.AsNoTracking()
                .Where(u => ids.Contains(u.UserId))
                .Select(u => new { u.UserId, Name = (u.FirstName + " " + u.LastName).Trim(), u.Email, u.Image })
                .ToDictionaryAsync(u => u.UserId, ct);

            TeamCoachDto Map(Guid id, bool owner, DateTime? since) => new()
            {
                UserId = id,
                Name = people.TryGetValue(id, out var p) && p.Name.Length > 0 ? p.Name : "Entrenador",
                Email = people.TryGetValue(id, out var q) ? q.Email : null,
                Image = people.TryGetValue(id, out var r) ? r.Image : null,
                IsOwner = owner,
                Since = since is { } d ? DateTime.SpecifyKind(d, DateTimeKind.Local).ToUniversalTime() : null,
            };

            var list = new List<TeamCoachDto> { Map(team.CoachId, true, null) };
            list.AddRange(members
                .Where(m => coachIds.Contains(m.UserId))
                .OrderBy(m => m.DateCreation)
                .Select(m => Map(m.UserId, false, m.DateCreation)));

            return ResponseContract<TeamCoachesDto>.Ok(new TeamCoachesDto
            {
                TeamId = team.TeamId,
                TeamName = string.IsNullOrWhiteSpace(team.NameTeam) ? "Equipo" : team.NameTeam!,
                AthleteCount = members.Count(m => !m.IsCoach),
                CanManage = me == team.CoachId,
                Coaches = list,
            });
        }

        public async Task<ResponseContract<bool>> RemoveAsync(Guid me, Guid teamId, Guid coachId, CancellationToken ct = default)
        {
            var team = await context.Teams.AsNoTracking()
                .Where(t => t.TeamId == teamId)
                .Select(t => new { t.CoachId, t.NameTeam })
                .FirstOrDefaultAsync(ct);
            if (team is null) return ResponseContract<bool>.NotFound("El equipo no existe.");
            if (coachId == team.CoachId)
                return ResponseContract<bool>.Invalid("El responsable del equipo no se puede quitar.");
            var leaving = coachId == me;
            if (!leaving && me != team.CoachId)
                return ResponseContract<bool>.Forbidden("Solo el responsable del equipo puede quitar entrenadores.");

            var isCoachMember = await context.TeamsUsers.AsNoTracking()
                .AnyAsync(tu => tu.TeamId == teamId && tu.UserId == coachId && tu.Status &&
                                tu.User!.UserRoles!.Any(r => r.RolId == RoleIds.Coach), ct);
            if (!isCoachMember) return ResponseContract<bool>.NotFound("Esa persona no es entrenador de este equipo.");

            var rows = await context.TeamsUsers.Where(tu => tu.TeamId == teamId && tu.UserId == coachId).ToListAsync(ct);
            foreach (var row in rows) row.Status = false;
            await context.SaveChangesAsync(ct);

            var teamName = string.IsNullOrWhiteSpace(team.NameTeam) ? "el equipo" : team.NameTeam!;
            try
            {
                if (leaving)
                {
                    var name = await Notifier.NameAsync(context, coachId, ct) ?? "Un entrenador";
                    await notifier.NotifyAsync(team.CoachId, coachId, NotificationKinds.Team,
                        $"{name} salió del equipo", $"{name} dejó de ser entrenador de {teamName}.",
                        teamId, ct, NotificationTargets.Team(teamId));
                }
                else
                {
                    var owner = await Notifier.NameAsync(context, me, ct) ?? "El responsable";
                    await notifier.NotifyAsync(coachId, me, NotificationKinds.Team,
                        $"Ya no eres entrenador de {teamName}", $"{owner} te quitó como entrenador de {teamName}.",
                        teamId, ct);
                }
            }
            catch { /* la salida ya quedó guardada */ }

            return ResponseContract<bool>.Ok(true, leaving ? $"Saliste de {teamName}." : "Entrenador quitado del equipo.");
        }
    }
}
