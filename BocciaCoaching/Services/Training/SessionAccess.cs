using System.Security.Claims;
using BocciaCoaching.Data;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Services.Planning;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Training
{
    /// <summary>
    /// ES: Quién puede ver o modificar una sesión de entrenamiento.
    /// <list type="bullet">
    /// <item>Modificar (crear, editar, borrar sesiones y ejercicios): el entrenador del macrociclo,
    /// un entrenador del equipo del macrociclo o un administrador. El atleta nunca: él solo
    /// registra su ejecución desde el reproductor (api/v1/athlete/training).</item>
    /// <item>Ver: además, el propio atleta y los entrenadores que colaboran en el macro.</item>
    /// </list>
    /// </summary>
    public interface ISessionAccess
    {
        Task<bool> CanManageMicrocycleAsync(ClaimsPrincipal user, Guid microcycleId, CancellationToken ct = default);
        Task<bool> CanManageSessionAsync(ClaimsPrincipal user, Guid sessionId, CancellationToken ct = default);
        Task<bool> CanManagePartAsync(ClaimsPrincipal user, Guid partId, CancellationToken ct = default);
        Task<bool> CanManageSectionAsync(ClaimsPrincipal user, Guid sectionId, CancellationToken ct = default);
        Task<bool> CanViewMicrocycleAsync(ClaimsPrincipal user, Guid microcycleId, CancellationToken ct = default);
        Task<bool> CanViewSessionAsync(ClaimsPrincipal user, Guid sessionId, CancellationToken ct = default);
    }

    public sealed class SessionAccess(ApplicationDbContext context, IMacrocycleCollabService collab) : ISessionAccess
    {
        private sealed record Owner(Guid MacrocycleId, Guid CoachId, Guid TeamId, Guid AthleteId);

        public async Task<bool> CanManageMicrocycleAsync(ClaimsPrincipal user, Guid microcycleId, CancellationToken ct = default) =>
            await ManageAsync(user, await context.Microcycles.AsNoTracking()
                .Where(m => m.MicrocycleId == microcycleId)
                .Select(m => new Owner(m.MacrocycleId, m.Macrocycle!.CoachId, m.Macrocycle.TeamId, m.Macrocycle.AthleteId))
                .FirstOrDefaultAsync(ct), ct);

        public async Task<bool> CanManageSessionAsync(ClaimsPrincipal user, Guid sessionId, CancellationToken ct = default) =>
            await ManageAsync(user, await SessionOwnerAsync(sessionId, ct), ct);

        public async Task<bool> CanManagePartAsync(ClaimsPrincipal user, Guid partId, CancellationToken ct = default) =>
            await ManageAsync(user, await context.SessionParts.AsNoTracking()
                .Where(p => p.SessionPartId == partId)
                .Select(p => new Owner(p.TrainingSession!.Microcycle!.MacrocycleId, p.TrainingSession.Microcycle.Macrocycle!.CoachId,
                    p.TrainingSession.Microcycle.Macrocycle.TeamId, p.TrainingSession.Microcycle.Macrocycle.AthleteId))
                .FirstOrDefaultAsync(ct), ct);

        public async Task<bool> CanManageSectionAsync(ClaimsPrincipal user, Guid sectionId, CancellationToken ct = default) =>
            await ManageAsync(user, await context.SessionSections.AsNoTracking()
                .Where(s => s.SessionSectionId == sectionId)
                .Select(s => new Owner(s.SessionPart!.TrainingSession!.Microcycle!.MacrocycleId,
                    s.SessionPart.TrainingSession.Microcycle.Macrocycle!.CoachId,
                    s.SessionPart.TrainingSession.Microcycle.Macrocycle.TeamId,
                    s.SessionPart.TrainingSession.Microcycle.Macrocycle.AthleteId))
                .FirstOrDefaultAsync(ct), ct);

        public async Task<bool> CanViewMicrocycleAsync(ClaimsPrincipal user, Guid microcycleId, CancellationToken ct = default)
        {
            var macroId = await context.Microcycles.AsNoTracking().Where(m => m.MicrocycleId == microcycleId)
                .Select(m => (Guid?)m.MacrocycleId).FirstOrDefaultAsync(ct);
            return macroId != null && (user.IsAdmin() || await collab.CanViewAsync(user.GetUserId(), macroId.Value, ct));
        }

        public async Task<bool> CanViewSessionAsync(ClaimsPrincipal user, Guid sessionId, CancellationToken ct = default)
        {
            var owner = await SessionOwnerAsync(sessionId, ct);
            if (owner == null) return false;
            if (user.IsAdmin() || owner.AthleteId == user.GetUserId()) return true;
            return await collab.CanViewAsync(user.GetUserId(), owner.MacrocycleId, ct) || await ManageAsync(user, owner, ct);
        }

        private Task<Owner?> SessionOwnerAsync(Guid sessionId, CancellationToken ct) =>
            context.TrainingSessions.AsNoTracking()
                .Where(s => s.TrainingSessionId == sessionId)
                .Select(s => new Owner(s.Microcycle!.MacrocycleId, s.Microcycle.Macrocycle!.CoachId,
                    s.Microcycle.Macrocycle.TeamId, s.Microcycle.Macrocycle.AthleteId))
                .FirstOrDefaultAsync(ct);

        private async Task<bool> ManageAsync(ClaimsPrincipal user, Owner? owner, CancellationToken ct)
        {
            if (owner == null) return false;
            if (user.IsAdmin()) return true;
            if (!user.IsInRole(AuthRoles.Coach)) return false;
            var userId = user.GetUserId();
            // Si el atleta salió del equipo del macro, nadie de ese equipo lo vuelve a editar.
            if ((await context.FormerAthletesAsync(owner.TeamId, ct)).Contains(owner.AthleteId)) return false;
            if (owner.CoachId == userId) return true;
            // Igual que el planificador: cualquier entrenador activo del equipo del macro.
            return await context.Teams.AnyAsync(t => t.TeamId == owner.TeamId &&
                (t.CoachId == userId ||
                 context.TeamsUsers.Any(c => c.TeamId == owner.TeamId && c.UserId == userId && c.Status &&
                                             c.User!.UserRoles!.Any(ur => ur.RolId == RoleIds.Coach))), ct);
        }
    }
}
