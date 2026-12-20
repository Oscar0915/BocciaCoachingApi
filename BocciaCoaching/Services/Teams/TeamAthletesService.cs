using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.TeamMembers
{
    /// <summary>ES: Equipo del que hace parte quien consulta (deportista).</summary>
    public sealed class MyTeamDto
    {
        public Guid TeamId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Image { get; set; }
        public Guid CoachId { get; set; }
        public string CoachName { get; set; } = string.Empty;
        public DateTime? Since { get; set; }
    }

    public interface ITeamAthletesService
    {
        /// <summary>ES: Equipos de los que hace parte el deportista, con su entrenador responsable.</summary>
        Task<ResponseContract<List<MyTeamDto>>> MyTeamsAsync(Guid me, CancellationToken ct = default);

        /// <summary>
        /// ES: Saca a un atleta del equipo: el atleta sale (su propio id) o un entrenador del equipo lo quita.
        /// Sus evaluaciones no se borran: siguen siendo suyas y las ve su entrenador actual.
        /// </summary>
        Task<ResponseContract<bool>> RemoveAsync(Guid me, Guid teamId, Guid athleteId, CancellationToken ct = default);
    }

    public sealed class TeamAthletesService(ApplicationDbContext context, INotifier notifier) : ITeamAthletesService
    {
        public async Task<ResponseContract<List<MyTeamDto>>> MyTeamsAsync(Guid me, CancellationToken ct = default)
        {
            var rows = await context.TeamsUsers.AsNoTracking()
                .Where(tu => tu.UserId == me && tu.Team!.Status != false)
                .Select(tu => new
                {
                    tu.TeamId,
                    tu.Team!.NameTeam,
                    tu.Team.Image,
                    tu.Team.CoachId,
                    CoachName = (tu.Team.Coach!.FirstName + " " + tu.Team.Coach.LastName).Trim(),
                    tu.DateCreation,
                })
                .ToListAsync(ct);
            return ResponseContract<List<MyTeamDto>>.Ok(rows
                .GroupBy(r => r.TeamId).Select(g => g.First())
                .OrderBy(r => r.NameTeam)
                .Select(r => new MyTeamDto
                {
                    TeamId = r.TeamId,
                    Name = string.IsNullOrWhiteSpace(r.NameTeam) ? "Equipo" : r.NameTeam!,
                    Image = r.Image,
                    CoachId = r.CoachId,
                    CoachName = string.IsNullOrWhiteSpace(r.CoachName) ? "Entrenador" : r.CoachName,
                    Since = r.DateCreation == default ? null : DateTime.SpecifyKind(r.DateCreation, DateTimeKind.Local).ToUniversalTime(),
                }).ToList());
        }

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
            // Si le queda un solo equipo, su macro vigente pasa a ese equipo.
            var moved = await BocciaCoaching.Services.Planning.ActiveMacroTransfer.TryAsync(context, athleteId, ct);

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

            foreach (var mv in moved)
            {
                try
                {
                    var name = await Notifier.NameAsync(context, athleteId, ct) ?? "Un deportista";
                    await notifier.NotifyAsync(mv.NewEditorId, athleteId, NotificationKinds.Planning,
                        "Macro activo en tu equipo",
                        $"El macro \"{mv.MacroName}\" de {name} pasó a tu equipo: ya puedes editarlo.",
                        mv.MacrocycleId, ct);
                }
                catch { /* el cambio ya quedó guardado */ }
            }

            return ResponseContract<bool>.Ok(true, leaving ? $"Saliste de {teamName}." : "Deportista quitado del equipo.");
        }
    }
}
