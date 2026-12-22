using BocciaCoaching.Data;
using BocciaCoaching.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Organizations
{
    /// <summary>
    /// ES: Plan que le da una entidad a sus miembros (entrenadores y atletas activos) mientras su paquete
    /// está vigente. Si el miembro paga un plan propio, se queda con el suyo (lo decide quien consulta).
    /// </summary>
    public static class OrganizationPlan
    {
        public sealed record Grant(SubscriptionType Plan, DateTime? EndsAt, string OrganizationName);

        public static async Task<Grant?> ForMemberAsync(ApplicationDbContext context, Guid userId, CancellationToken ct = default)
        {
            var now = DateTime.UtcNow;
            var rows = await (
                from m in context.OrganizationMembers.AsNoTracking()
                join o in context.Organizations.AsNoTracking() on m.OrganizationId equals o.OrganizationId
                join t in context.SubscriptionTypes.AsNoTracking() on o.SubscriptionTypeId equals (Guid?)t.SubscriptionTypeId
                where m.UserId == userId && m.Status == "active" && (m.Role == "coach" || m.Role == "athlete")
                      && o.Status == "active" && (o.EndsAt == null || o.EndsAt > now) && t.IsActive
                select new { Plan = t, o.EndsAt, o.Name })
                .ToListAsync(ct);
            // Si está en varias entidades, el plan más completo (el de mayor precio).
            var best = rows.OrderByDescending(r => r.Plan.PriceInCents).FirstOrDefault();
            return best == null ? null : new Grant(best.Plan, best.EndsAt, best.Name);
        }
    }
}
