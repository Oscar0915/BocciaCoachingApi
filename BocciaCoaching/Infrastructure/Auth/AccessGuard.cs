using System.Security.Claims;
using BocciaCoaching.Data;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Infrastructure.Auth;

/// <summary>
/// ES: Reglas de acceso a datos de otros usuarios, compartidas por los controladores.
/// - Admin: todo.
/// - Equipo: lo administra su entrenador (Team.CoachId) o un co-entrenador activo; lo ven además
///   sus miembros activos.
/// - Atleta: lo ve él mismo o un entrenador de alguno de sus equipos.
/// - Datos "de un usuario" (coachId/userId en la ruta): solo el propio usuario o un Admin.
/// </summary>
public interface IAccessGuard
{
    bool IsSelfOrAdmin(ClaimsPrincipal user, Guid userId);
    Task<bool> CanManageTeamAsync(ClaimsPrincipal user, Guid teamId, CancellationToken ct = default);
    Task<bool> CanViewTeamAsync(ClaimsPrincipal user, Guid teamId, CancellationToken ct = default);
    Task<bool> CanViewAthleteAsync(ClaimsPrincipal user, Guid athleteId, CancellationToken ct = default);

    /// <summary>ES: Equipo de una evaluación (fuerza, direccion o saremas). Null si no existe.</summary>
    Task<Guid?> EvaluationTeamAsync(EvaluationKind kind, Guid evaluationId, CancellationToken ct = default);

    /// <summary>ES: Administra la evaluación quien administra su equipo.</summary>
    Task<bool> CanManageEvaluationAsync(ClaimsPrincipal user, EvaluationKind kind, Guid evaluationId, CancellationToken ct = default);

    /// <summary>ES: La ven el entrenador y los miembros de su equipo.</summary>
    Task<bool> CanViewEvaluationAsync(ClaimsPrincipal user, EvaluationKind kind, Guid evaluationId, CancellationToken ct = default);
}

public enum EvaluationKind { Strength, Direction, Saremas }

public sealed class AccessGuard(ApplicationDbContext context) : IAccessGuard
{
    public bool IsSelfOrAdmin(ClaimsPrincipal user, Guid userId) =>
        user.IsAdmin() || (userId != Guid.Empty && userId == user.GetUserId());

    public async Task<bool> CanManageTeamAsync(ClaimsPrincipal user, Guid teamId, CancellationToken ct = default)
    {
        if (user.IsAdmin()) return true;
        var me = user.GetUserId();
        return await context.Teams.AsNoTracking().AnyAsync(t => t.TeamId == teamId &&
            (t.CoachId == me ||
             context.TeamsUsers.Any(c => c.TeamId == teamId && c.UserId == me && c.Status &&
                                         c.User!.UserRoles!.Any(ur => ur.RolId == RoleIds.Coach))), ct);
    }

    public async Task<bool> CanViewTeamAsync(ClaimsPrincipal user, Guid teamId, CancellationToken ct = default)
    {
        if (await CanManageTeamAsync(user, teamId, ct)) return true;
        var me = user.GetUserId();
        return await context.TeamsUsers.AsNoTracking().AnyAsync(m => m.TeamId == teamId && m.UserId == me && m.Status, ct);
    }

    public async Task<Guid?> EvaluationTeamAsync(EvaluationKind kind, Guid evaluationId, CancellationToken ct = default) => kind switch
    {
        EvaluationKind.Strength => await context.AssessStrengths.AsNoTracking()
            .Where(e => e.AssessStrengthId == evaluationId).Select(e => (Guid?)e.TeamId).FirstOrDefaultAsync(ct),
        EvaluationKind.Direction => await context.AssessDirections.AsNoTracking()
            .Where(e => e.AssessDirectionId == evaluationId).Select(e => (Guid?)e.TeamId).FirstOrDefaultAsync(ct),
        _ => await context.SaremasEvaluations.AsNoTracking()
            .Where(e => e.SaremasEvaluationId == evaluationId).Select(e => (Guid?)e.TeamId).FirstOrDefaultAsync(ct),
    };

    public async Task<bool> CanManageEvaluationAsync(ClaimsPrincipal user, EvaluationKind kind, Guid evaluationId, CancellationToken ct = default)
    {
        if (user.IsAdmin()) return true;
        var team = await EvaluationTeamAsync(kind, evaluationId, ct);
        return team is { } t && await CanManageTeamAsync(user, t, ct);
    }

    public async Task<bool> CanViewEvaluationAsync(ClaimsPrincipal user, EvaluationKind kind, Guid evaluationId, CancellationToken ct = default)
    {
        if (user.IsAdmin()) return true;
        var team = await EvaluationTeamAsync(kind, evaluationId, ct);
        return team is { } t && await CanViewTeamAsync(user, t, ct);
    }

    public async Task<bool> CanViewAthleteAsync(ClaimsPrincipal user, Guid athleteId, CancellationToken ct = default)
    {
        if (IsSelfOrAdmin(user, athleteId)) return true;
        var me = user.GetUserId();
        return await context.TeamsUsers.AsNoTracking()
            .Where(m => m.UserId == athleteId && m.Status)
            .AnyAsync(m =>
                context.Teams.Any(t => t.TeamId == m.TeamId && t.CoachId == me) ||
                context.TeamsUsers.Any(c => c.TeamId == m.TeamId && c.UserId == me && c.Status &&
                                            c.User!.UserRoles!.Any(ur => ur.RolId == RoleIds.Coach)), ct);
    }
}

/// <summary>ES: Respuesta 403 con el contrato estándar.</summary>
public static class AccessDenied
{
    public const string Message = "No tienes acceso a esta información.";

    public static Microsoft.AspNetCore.Mvc.ObjectResult Denied<T>(this Microsoft.AspNetCore.Mvc.ControllerBase controller, string? message = null) =>
        controller.StatusCode(StatusCodes.Status403Forbidden,
            BocciaCoaching.Models.DTO.General.ResponseContract<T>.Forbidden(message ?? Message));
}
