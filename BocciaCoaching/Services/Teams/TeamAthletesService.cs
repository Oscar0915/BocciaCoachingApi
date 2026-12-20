using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.TeamMembers
{
    public interface ITeamAthletesService
    {
        /// <summary>
        /// ES: Saca a un atleta del equipo: el atleta sale (su propio id) o un entrenador del equipo lo quita.
        /// Sus evaluaciones no se borran: siguen siendo suyas y las ve su entrenador actual.
        /// </summary>
        Task<ResponseContract<bool>> RemoveAsync(Guid me, Guid teamId, Guid athleteId, CancellationToken ct = default);
    }

    public sealed class TeamAthletesService(ApplicationDbContext context, INotifier notifier) : ITeamAthletesService
    {
        public async Task<ResponseContract<bool>> RemoveAsync(Guid me, Guid teamId, Guid athleteId, CancellationToken ct = default)
        {
            var team = await context.Teams.AsNoTracking()
                .Where(t => t.TeamId == teamId)
                .Select(t => new { t.CoachId, t.NameTeam })
                .FirstOrDefaultAsync(ct);
            if (team is null) return ResponseContract<bool>.NotFound("El equipo no existe.");

            var leaving = me == athleteId;
            if (!leaving)
            {
                var canManage = team.CoachId == me || await context.TeamsUsers.AsNoTracking()
                    .AnyAsync(tu => tu.TeamId == teamId && tu.UserId == me &&
                                    tu.User!.UserRoles!.Any(r => r.RolId == RoleIds.Coach), ct);
                if (!canManage) return ResponseContract<bool>.Forbidden("Solo los entrenadores del equipo pueden quitar deportistas.");
            }

            var rows = await context.TeamsUsers
                .Where(tu => tu.TeamId == teamId && tu.UserId == athleteId &&
                             !tu.User!.UserRoles!.Any(r => r.RolId == RoleIds.Coach))
                .ToListAsync(ct);
            if (rows.Count == 0)
                return ResponseContract<bool>.NotFound(leaving ? "No haces parte de este equipo." : "Ese deportista no hace parte del equipo.");

            foreach (var row in rows) row.Status = false;
            await context.SaveChangesAsync(ct);

            var teamName = string.IsNullOrWhiteSpace(team.NameTeam) ? "el equipo" : team.NameTeam!;
            try
            {
                if (leaving)
                {
                    var name = await Notifier.NameAsync(context, athleteId, ct) ?? "Un deportista";
                    await notifier.NotifyAsync(team.CoachId, athleteId, NotificationKinds.Team,
                        $"{name} salió del equipo", $"{name} salió de {teamName}. Sus evaluaciones siguen siendo suyas.",
                        teamId, ct, NotificationTargets.Team(teamId));
                }
                else
                {
                    var coach = await Notifier.NameAsync(context, me, ct) ?? "Tu entrenador";
                    await notifier.NotifyAsync(athleteId, me, NotificationKinds.Team,
                        $"Ya no haces parte de {teamName}",
                        $"{coach} te quitó de {teamName}. Tus evaluaciones siguen siendo tuyas y las verá tu próximo entrenador.",
                        teamId, ct);
                }
            }
            catch { /* la salida ya quedó guardada */ }

            return ResponseContract<bool>.Ok(true, leaving ? $"Saliste de {teamName}." : "Deportista quitado del equipo.");
        }
    }
}
