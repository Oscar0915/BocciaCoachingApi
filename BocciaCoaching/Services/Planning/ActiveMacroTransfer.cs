using BocciaCoaching.Data;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Planning
{
    /// <summary>
    /// ES: Macro activo que pasa al equipo actual del atleta. Si el atleta salió del equipo de su macro
    /// vigente y hoy está en un solo equipo, el macro pasa a ese equipo (lo edita su responsable sin pedir
    /// permiso). Los macros terminados o archivados quedan como historial.
    /// </summary>
    public static class ActiveMacroTransfer
    {
        public sealed record Moved(Guid MacrocycleId, string MacroName, Guid TeamId, Guid NewEditorId);

        /// <summary>ES: Revisa y mueve los macros vigentes del atleta. Devuelve los que pasaron de equipo.</summary>
        public static async Task<List<Moved>> TryAsync(ApplicationDbContext context, Guid athleteId, CancellationToken ct = default)
        {
            // Equipos actuales del atleta (la fila inactiva no cuenta).
            var teams = await context.TeamsUsers.AsNoTracking()
                .Where(tu => tu.UserId == athleteId && tu.Team!.Status != false)
                .Select(tu => new { tu.TeamId, tu.Team!.CoachId })
                .Distinct()
                .ToListAsync(ct);
            if (teams.Count != 1) return new();
            var current = teams[0];

            var today = DateTime.Now.Date;
            var candidates = await context.Macrocycles
                .Where(m => m.AthleteId == athleteId && m.ArchivedAt == null &&
                            m.StartDate.Date <= today && m.EndDate.Date >= today &&
                            m.TeamId != current.TeamId)
                .ToListAsync(ct);
            var moved = new List<Moved>();
            foreach (var m in candidates)
            {
                // Solo si salió del equipo del macro (si sigue en él, no es este caso).
                if (!(await context.FormerAthletesAsync(m.TeamId, ct)).Contains(athleteId)) continue;
                m.TeamId = current.TeamId;
                m.CoachId = current.CoachId;
                m.PendingEditorId = null;
                m.PendingEditorAt = null;
                m.UpdatedAt = DateTime.UtcNow;
                moved.Add(new Moved(m.MacrocycleId, m.Name, current.TeamId, current.CoachId));
            }
            if (moved.Count > 0) await context.SaveChangesAsync(ct);
            return moved;
        }
    }
}
