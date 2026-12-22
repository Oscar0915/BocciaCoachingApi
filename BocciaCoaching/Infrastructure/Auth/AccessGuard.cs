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

    /// <summary>
    /// ES: Nombre de la entidad dueña del equipo; null si no es de una entidad. En esos equipos el
    /// entrenador no agrega integrantes (ver <see cref="OrgAccess.ManagedByOrganization"/>).
    /// </summary>
    Task<string?> TeamOrganizationNameAsync(Guid teamId, CancellationToken ct = default);

    /// <summary>
    /// ES: Solo lectura: lo anterior más el administrador de una entidad donde el atleta es miembro activo.
    /// No usar para crear o editar (macros, sesiones).
    /// </summary>
    Task<bool> CanReadAthleteAsync(ClaimsPrincipal user, Guid athleteId, CancellationToken ct = default);

    /// <summary>ES: Equipo de una evaluación (fuerza, direccion o saremas). Null si no existe.</summary>
    Task<Guid?> EvaluationTeamAsync(EvaluationKind kind, Guid evaluationId, CancellationToken ct = default);

    /// <summary>ES: Administra la evaluación quien administra su equipo.</summary>
    Task<bool> CanManageEvaluationAsync(ClaimsPrincipal user, EvaluationKind kind, Guid evaluationId, CancellationToken ct = default);

    /// <summary>ES: La ven el entrenador y los miembros de su equipo, y el deportista que participó aunque ya no esté.</summary>
    Task<bool> CanViewEvaluationAsync(ClaimsPrincipal user, EvaluationKind kind, Guid evaluationId, CancellationToken ct = default);

    /// <summary>
    /// ES: Deportistas cuyos resultados no se muestran en una evaluación de equipo. Al equipo se le ocultan
    /// los que salieron de él; al deportista que salió se le muestran solo los suyos.
    /// </summary>
    Task<HashSet<Guid>> HiddenAthletesAsync(ClaimsPrincipal user, EvaluationKind kind, Guid evaluationId, CancellationToken ct = default);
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

    public Task<string?> TeamOrganizationNameAsync(Guid teamId, CancellationToken ct = default) =>
        OrgAccess.TeamOrganizationNameAsync(context, teamId, ct);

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
        if (team is not { } t) return false;
        if (await CanViewTeamAsync(user, t, ct) || await ParticipatedAsync(user.GetUserId(), kind, evaluationId, ct)) return true;
        // Entidad: ve la evaluación si participó alguno de sus atletas (solo sus resultados, ver HiddenAthletesAsync).
        var orgAthletes = await OrgAccess.AthletesAdministeredByAsync(context, user.GetUserId(), ct);
        return orgAthletes.Count > 0 && (await ParticipantsAsync(kind, evaluationId, ct)).Any(orgAthletes.Contains);
    }

    private Task<bool> ParticipatedAsync(Guid userId, EvaluationKind kind, Guid evaluationId, CancellationToken ct) => kind switch
    {
        EvaluationKind.Strength => context.AthletesToEvaluated.AsNoTracking()
            .AnyAsync(a => a.AssessStrengthId == evaluationId && a.AthleteId == userId, ct),
        EvaluationKind.Direction => context.AthletesToEvaluatedDirection.AsNoTracking()
            .AnyAsync(a => a.AssessDirectionId == evaluationId && a.AthleteId == userId, ct),
        _ => context.SaremasAthleteEvaluations.AsNoTracking()
            .AnyAsync(a => a.SaremasEvalId == evaluationId && a.AthleteId == userId, ct),
    };

    private Task<List<Guid>> ParticipantsAsync(EvaluationKind kind, Guid evaluationId, CancellationToken ct) => kind switch
    {
        EvaluationKind.Strength => context.AthletesToEvaluated.AsNoTracking()
            .Where(a => a.AssessStrengthId == evaluationId).Select(a => a.AthleteId).Distinct().ToListAsync(ct),
        EvaluationKind.Direction => context.AthletesToEvaluatedDirection.AsNoTracking()
            .Where(a => a.AssessDirectionId == evaluationId).Select(a => a.AthleteId).Distinct().ToListAsync(ct),
        _ => context.SaremasAthleteEvaluations.AsNoTracking()
            .Where(a => a.SaremasEvalId == evaluationId).Select(a => a.AthleteId).Distinct().ToListAsync(ct),
    };

    public async Task<HashSet<Guid>> HiddenAthletesAsync(ClaimsPrincipal user, EvaluationKind kind, Guid evaluationId, CancellationToken ct = default)
    {
        if (user.IsAdmin()) return new HashSet<Guid>();
        var team = await EvaluationTeamAsync(kind, evaluationId, ct);
        if (team is not { } t) return new HashSet<Guid>();
        var me = user.GetUserId();
        if (await CanViewTeamAsync(user, t, ct))
        {
            var former = await context.FormerAthletesAsync(t, ct);
            former.Remove(me);
            return former;
        }
        // Deportista que ya no está en el equipo: solo sus propios resultados.
        // Entidad: solo los resultados de sus atletas.
        var others = (await ParticipantsAsync(kind, evaluationId, ct)).ToHashSet();
        others.Remove(me);
        var orgAthletes = await OrgAccess.AthletesAdministeredByAsync(context, me, ct);
        others.ExceptWith(orgAthletes);
        return others;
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

    public async Task<bool> CanReadAthleteAsync(ClaimsPrincipal user, Guid athleteId, CancellationToken ct = default) =>
        await CanViewAthleteAsync(user, athleteId, ct) ||
        await OrgAccess.AdministersAthleteAsync(context, user.GetUserId(), athleteId, ct);
}

/// <summary>ES: Lo que puede ver el administrador de una entidad: sus atletas activos.</summary>
public static class OrgAccess
{
    /// <summary>ES: Mensaje cuando alguien distinto de la entidad intenta sumar integrantes a un equipo suyo.</summary>
    public static string ManagedByOrganization(string orgName) =>
        $"Este equipo es de {orgName}. Los atletas y entrenadores solo los agrega la entidad.";

    /// <summary>ES: Nombre de la entidad dueña del equipo; null si el equipo no es de una entidad.</summary>
    public static Task<string?> TeamOrganizationNameAsync(ApplicationDbContext context, Guid teamId, CancellationToken ct = default) =>
        context.Teams.AsNoTracking()
            .Where(t => t.TeamId == teamId && t.OrganizationId != null)
            .Select(t => context.Organizations.Where(o => o.OrganizationId == t.OrganizationId).Select(o => o.Name).FirstOrDefault() ?? "una entidad")
            .FirstOrDefaultAsync(ct);

    public static Task<bool> AdministersAthleteAsync(ApplicationDbContext context, Guid userId, Guid athleteId, CancellationToken ct = default) =>
        context.OrganizationMembers.AsNoTracking().AnyAsync(a =>
            a.UserId == userId && a.Role == "admin" && a.Status == "active" &&
            context.OrganizationMembers.Any(m => m.OrganizationId == a.OrganizationId && m.UserId == athleteId &&
                                                 m.Role == "athlete" && m.Status == "active"), ct);

    /// <summary>
    /// ES: Hasta cuándo ve la entidad el historial del atleta. Ok=false: no es (ni fue) atleta de una
    /// entidad que administre. Until=null: es atleta activo, lo ve todo. Until=fecha: lo retiraron o se
    /// fue; la entidad conserva solo lo anterior a esa fecha y lo nuevo queda solo para el atleta.
    /// </summary>
    public static async Task<(bool Ok, DateTime? Until)> AthleteHistoryCutoffAsync(ApplicationDbContext context, Guid userId, Guid athleteId, CancellationToken ct = default)
    {
        var orgs = context.OrganizationMembers.AsNoTracking()
            .Where(a => a.UserId == userId && a.Role == "admin" && a.Status == "active")
            .Select(a => a.OrganizationId);
        var rows = await context.OrganizationMembers.AsNoTracking()
            .Where(m => orgs.Contains(m.OrganizationId) && m.UserId == athleteId && m.Role == "athlete" &&
                        (m.Status == "active" || ((m.Status == "removed" || m.Status == "left") && m.EndedAt != null)))
            .Select(m => new { m.Status, m.EndedAt })
            .ToListAsync(ct);
        if (rows.Count == 0) return (false, null);
        if (rows.Any(r => r.Status == "active")) return (true, null);
        return (true, rows.Max(r => r.EndedAt));
    }

    public static async Task<HashSet<Guid>> AthletesAdministeredByAsync(ApplicationDbContext context, Guid userId, CancellationToken ct = default)
    {
        var orgs = await context.OrganizationMembers.AsNoTracking()
            .Where(a => a.UserId == userId && a.Role == "admin" && a.Status == "active")
            .Select(a => a.OrganizationId).ToListAsync(ct);
        if (orgs.Count == 0) return new HashSet<Guid>();
        var ids = await context.OrganizationMembers.AsNoTracking()
            .Where(m => orgs.Contains(m.OrganizationId) && m.Role == "athlete" && m.Status == "active" && m.UserId != null)
            .Select(m => m.UserId!.Value).ToListAsync(ct);
        return ids.ToHashSet();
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
