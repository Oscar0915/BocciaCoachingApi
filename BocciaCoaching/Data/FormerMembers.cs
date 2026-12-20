using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Data
{
    /// <summary>
    /// ES: Deportistas que salieron de un equipo (tienen la fila inactiva y ninguna activa). Sus evaluaciones
    /// se conservan, pero el equipo que dejaron ya no ve sus resultados.
    /// </summary>
    public static class FormerMembers
    {
        public static async Task<HashSet<Guid>> FormerAthletesAsync(this ApplicationDbContext context, Guid teamId,
            CancellationToken ct = default)
        {
            var rows = await context.TeamsUsers.IgnoreQueryFilters().AsNoTracking()
                .Where(tu => tu.TeamId == teamId)
                .Select(tu => new { tu.UserId, tu.Status })
                .ToListAsync(ct);
            return rows.GroupBy(r => r.UserId)
                .Where(g => !g.Any(r => r.Status))
                .Select(g => g.Key)
                .ToHashSet();
        }
    }
}
