using BocciaCoaching.Data;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Features
{
    /// <summary>
    /// ES: Para quién es un plan (<see cref="SubscriptionType.Audience"/>). Los de entrenador y los de atleta son
    /// planes distintos, cada uno con su precio y sus funciones. Los de entidad sirven para los dos roles, pero no se
    /// venden en la app: se asignan a una entidad. Null es un plan anterior, sin separar.
    /// </summary>
    public static class PlanAudience
    {
        public const string Coach = "coach";
        public const string Athlete = "athlete";
        public const string Organization = "organization";

        /// <summary>ES: Precio máximo en pesos (se guarda en centavos en un entero).</summary>
        public const decimal MaxCop = 20_000_000m;

        public static bool IsValid(string? audience) => audience is Coach or Athlete or Organization;

        /// <summary>ES: "Coach" → "coach"; "Athlete" → "athlete".</summary>
        public static string ForRole(string role) => role.ToLowerInvariant();

        /// <summary>ES: El plan da funciones a ese rol (Coach | Athlete).</summary>
        public static bool Includes(string? audience, string role) =>
            audience is null or Organization || string.Equals(audience, role, StringComparison.OrdinalIgnoreCase);

        /// <summary>ES: El plan se le puede ofrecer en la app a alguien con ese rol.</summary>
        public static bool IsSoldTo(string? audience, string role) =>
            audience != Organization && Includes(audience, role);

        /// <summary>ES: Roles con plan (Coach y/o Athlete) entre los del usuario.</summary>
        public static List<string> RolesOf(IEnumerable<Guid> roleIds)
        {
            var ids = roleIds.ToHashSet();
            var roles = new List<string>();
            if (ids.Contains(RoleIds.Coach)) roles.Add(AuthRoles.Coach);
            if (ids.Contains(RoleIds.Athlete)) roles.Add(AuthRoles.Athlete);
            return roles;
        }

        /// <summary>ES: Rol con el que se elige el plan por defecto: entrenador si lo es; si no, atleta.</summary>
        public static string? MainRole(IEnumerable<Guid> roleIds) => RolesOf(roleIds).FirstOrDefault();

        /// <summary>ES: Plan por defecto activo del rol; primero el propio del rol y después el que sirve para los dos.</summary>
        public static IQueryable<SubscriptionType> Defaults(ApplicationDbContext context, string? role)
        {
            var defaults = context.SubscriptionTypes.AsNoTracking().Where(t => t.IsDefault && t.IsActive);
            if (role is null) return defaults.OrderBy(t => t.Audience == null ? 0 : 1);
            var audience = ForRole(role);
            return defaults
                .Where(t => t.Audience == null || t.Audience == audience)
                .OrderBy(t => t.Audience == audience ? 0 : 1);
        }

        /// <summary>ES: Por qué ese plan no se le puede dar a alguien con esos roles, o null si se puede.</summary>
        public static string? AssignError(SubscriptionType plan, IEnumerable<Guid> roleIds) => plan.Audience switch
        {
            null => null,
            Organization => $"El plan {plan.Name} es para entidades.",
            var audience when RolesOf(roleIds).Any(r => Includes(audience, r)) => null,
            Coach => $"El plan {plan.Name} es solo para entrenadores.",
            _ => $"El plan {plan.Name} es solo para atletas.",
        };
    }
}
