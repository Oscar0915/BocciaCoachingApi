using BocciaCoaching.Utils;

namespace BocciaCoaching.Infrastructure.Auth;

/// <summary>
/// ES: Nombres de rol que viajan en el claim "role" del token y se usan en
/// <c>[Authorize(Roles = ...)]</c>. Se derivan de los GUID fijos de <see cref="RoleIds"/>.
/// </summary>
public static class AuthRoles
{
    public const string Admin = "Admin";
    public const string Coach = "Coach";
    public const string Athlete = "Athlete";
    public const string Support = "Support";
    public const string Moderator = "Moderator";
    /// <summary>ES: Administrador de una entidad (federación, liga, club).</summary>
    public const string Entity = "Entity";
    /// <summary>ES: Profesional del equipo biomédico de una entidad.</summary>
    public const string Biomedical = "Biomedical";

    /// <summary>ES: Roles con acceso al back office (PQRS, tickets, dashboard).</summary>
    public const string BackOffice = Admin + "," + Support;

    /// <summary>ES: Roles que moderan la comunidad en el back office.</summary>
    public const string Moderation = Admin + "," + Moderator;

    public static string? FromRoleId(Guid roleId)
    {
        if (roleId == RoleIds.Admin) return Admin;
        if (roleId == RoleIds.Coach) return Coach;
        if (roleId == RoleIds.Athlete) return Athlete;
        if (roleId == RoleIds.Support) return Support;
        if (roleId == RoleIds.Moderator) return Moderator;
        if (roleId == RoleIds.Entity) return Entity;
        if (roleId == RoleIds.Biomedical) return Biomedical;
        return null;
    }

    /// <summary>ES: Todos los roles del sistema.</summary>
    public static readonly IReadOnlyList<string> All = new[] { Admin, Coach, Athlete, Support, Moderator, Entity, Biomedical };

    /// <summary>ES: GUID del rol a partir de su nombre (sin distinguir mayúsculas). Null si no existe.</summary>
    public static Guid? ToRoleId(string? roleName) => roleName?.Trim().ToLowerInvariant() switch
    {
        "admin" => RoleIds.Admin,
        "coach" => RoleIds.Coach,
        "athlete" => RoleIds.Athlete,
        "support" => RoleIds.Support,
        "moderator" or "moderador" => RoleIds.Moderator,
        "entity" or "entidad" => RoleIds.Entity,
        "biomedical" or "biomedico" or "biomédico" => RoleIds.Biomedical,
        _ => null
    };

    /// <summary>ES: Roles que un usuario puede elegir al registrarse por sí mismo.</summary>
    public static bool IsSelfAssignable(Guid roleId) => roleId == RoleIds.Coach || roleId == RoleIds.Athlete;
}
