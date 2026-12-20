using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.Macrocycle;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Repositories.Interfaces.IMacrocycle;
using Microsoft.EntityFrameworkCore;
using MacrocycleEntity = BocciaCoaching.Models.Entities.Macrocycle;

namespace BocciaCoaching.Repositories.Macrocycle
{
    public class MacrocycleRepository : IMacrocycleRepository
    {
        private readonly ApplicationDbContext _context;

        public MacrocycleRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<MacrocycleEntity> CreateAsync(MacrocycleEntity macrocycle)
        {
            await _context.Macrocycles.AddAsync(macrocycle);
            await _context.SaveChangesAsync();
            return macrocycle;
        }

        public async Task<List<MacrocycleSummaryDto>> GetByAthleteAsync(Guid athleteId)
        {
            return await _context.Macrocycles
                .AsNoTracking()
                .Where(m => m.AthleteId == athleteId)
                .OrderByDescending(m => m.StartDate)
                .Select(m => new MacrocycleSummaryDto
                {
                    MacrocycleId = m.MacrocycleId,
                    Name = m.Name,
                    AthleteName = m.AthleteName,
                    AthleteId = m.AthleteId,
                    StartDate = m.StartDate,
                    EndDate = m.EndDate,
                    EventCount = m.Events.Count,
                    CoachId = m.CoachId,
                    CoachName = m.Coach != null ? m.Coach.FirstName + " " + m.Coach.LastName : "",
                    TeamId = m.TeamId,
                    TeamName = m.Team != null ? m.Team.NameTeam : "",
                    CreatedAt = m.CreatedAt,
                    ArchivedAt = m.ArchivedAt,
                    EditorName = m.Coach != null ? m.Coach.FirstName + " " + m.Coach.LastName : null
                })
                .ToListAsync();
        }

        public async Task<List<MacrocycleSummaryDto>> GetByTeamAsync(Guid teamId)
        {
            return await _context.Macrocycles
                .AsNoTracking()
                // Del equipo (si el atleta sigue en él: si salió, el equipo ya no lo ve) o el activo de
                // cada atleta del equipo, aunque sea de otro equipo (su planificación lo acompaña).
                .Where(m => (m.TeamId == teamId && _context.TeamsUsers.Any(tu => tu.TeamId == teamId && tu.UserId == m.AthleteId)) ||
                            (m.ArchivedAt == null && _context.TeamsUsers.Any(tu => tu.TeamId == teamId && tu.UserId == m.AthleteId && tu.Status)))
                .OrderByDescending(m => m.StartDate)
                .Select(m => new MacrocycleSummaryDto
                {
                    MacrocycleId = m.MacrocycleId,
                    Name = m.Name,
                    AthleteName = m.AthleteName,
                    AthleteId = m.AthleteId,
                    StartDate = m.StartDate,
                    EndDate = m.EndDate,
                    EventCount = m.Events.Count,
                    CoachId = m.CoachId,
                    CoachName = m.Coach != null ? m.Coach.FirstName + " " + m.Coach.LastName : "",
                    TeamId = m.TeamId,
                    TeamName = m.Team != null ? m.Team.NameTeam : "",
                    CreatedAt = m.CreatedAt,
                    ArchivedAt = m.ArchivedAt,
                    EditorName = m.Coach != null ? m.Coach.FirstName + " " + m.Coach.LastName : null
                })
                .ToListAsync();
        }

        /// <summary>
        /// Macrociclo completo (con seguimiento de cambios, para editar).
        /// <para>
        /// Se usa <c>AsSplitQuery</c>: con una sola consulta, los JOIN de eventos × etapas ×
        /// mesociclos × semanas × días multiplicaban las filas (un macrociclo de un año podía devolver
        /// decenas de miles de filas). Separado son 6 consultas pequeñas.
        /// </para>
        /// </summary>
        public async Task<MacrocycleEntity?> GetByIdAsync(Guid macrocycleId)
        {
            return await FullQuery()
                .FirstOrDefaultAsync(m => m.MacrocycleId == macrocycleId);
        }

        /// <summary>Igual que <see cref="GetByIdAsync"/> pero sin seguimiento (solo lectura, más rápido).</summary>
        public async Task<MacrocycleEntity?> GetByIdReadOnlyAsync(Guid macrocycleId)
        {
            return await FullQuery()
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.MacrocycleId == macrocycleId);
        }

        private IQueryable<MacrocycleEntity> FullQuery() =>
            _context.Macrocycles
                .Include(m => m.Events)
                .Include(m => m.Periods)
                .Include(m => m.Mesocycles)
                .Include(m => m.Microcycles)
                    .ThenInclude(mi => mi.MicrocycleType)
                .Include(m => m.Microcycles)
                    .ThenInclude(mi => mi.Days)
                .AsSplitQuery();

        /// <summary>
        /// Resumen liviano de los macrociclos de un equipo para la lista: datos generales, eventos y
        /// etapas, y solo los conteos de mesociclos y semanas (sin semanas ni días).
        /// </summary>
        public async Task<List<MacrocycleOverviewDto>> GetTeamOverviewAsync(Guid teamId)
        {
            return await _context.Macrocycles
                .AsNoTracking()
                // Del equipo (si el atleta sigue en él: si salió, el equipo ya no lo ve) o el activo de
                // cada atleta del equipo, aunque sea de otro equipo (su planificación lo acompaña).
                .Where(m => (m.TeamId == teamId && _context.TeamsUsers.Any(tu => tu.TeamId == teamId && tu.UserId == m.AthleteId)) ||
                            (m.ArchivedAt == null && _context.TeamsUsers.Any(tu => tu.TeamId == teamId && tu.UserId == m.AthleteId && tu.Status)))
                .OrderByDescending(m => m.StartDate)
                .Select(m => new MacrocycleOverviewDto
                {
                    MacrocycleId = m.MacrocycleId,
                    Name = m.Name,
                    AthleteId = m.AthleteId,
                    AthleteName = m.AthleteName,
                    StartDate = m.StartDate,
                    EndDate = m.EndDate,
                    Notes = m.Notes,
                    CoachId = m.CoachId,
                    TeamId = m.TeamId,
                    CreatedAt = m.CreatedAt,
                    UpdatedAt = m.UpdatedAt,
                    ArchivedAt = m.ArchivedAt,
                    EditorName = m.Coach != null ? m.Coach.FirstName + " " + m.Coach.LastName : null,
                    MesocycleCount = m.Mesocycles.Count,
                    WeekCount = m.Microcycles.Count,
                    PlanningModel = m.Mesocycles.Any(x => x.Type == "acumulacion" || x.Type == "transformacion" || x.Type == "realizacion")
                        ? "bloques"
                        : "clasico",
                    Events = m.Events
                        .OrderBy(e => e.StartDate)
                        .Select(e => new MacrocycleEventResponseDto
                        {
                            MacrocycleEventId = e.MacrocycleEventId,
                            Name = e.Name,
                            Type = e.Type,
                            Level = e.Level,
                            StartDate = e.StartDate,
                            EndDate = e.EndDate,
                            Location = e.Location,
                            PlaceCode = e.PlaceCode,
                            Notes = e.Notes
                        }).ToList(),
                    Periods = m.Periods
                        .OrderBy(p => p.StartDate)
                        .Select(p => new MacrocyclePeriodResponseDto
                        {
                            MacrocyclePeriodId = p.MacrocyclePeriodId,
                            Name = p.Name,
                            Type = p.Type,
                            StageCode = p.StageCode,
                            StartDate = p.StartDate,
                            EndDate = p.EndDate,
                            Weeks = p.Weeks
                        }).ToList()
                })
                .AsSplitQuery()
                .ToListAsync();
        }

        public async Task<bool> UpdateAsync(MacrocycleEntity macrocycle)
        {
            try
            {
                macrocycle.UpdatedAt = DateTime.Now;
                _context.Macrocycles.Update(macrocycle);
                await _context.SaveChangesAsync();
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error en UpdateAsync: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> DeleteAsync(Guid macrocycleId)
        {
            try
            {
                var macrocycle = await _context.Macrocycles
                    .FirstOrDefaultAsync(m => m.MacrocycleId == macrocycleId);
                if (macrocycle == null) return false;

                // Delete child entities first
                var events = await _context.MacrocycleEvents.Where(e => e.MacrocycleId == macrocycleId).ToListAsync();
                _context.MacrocycleEvents.RemoveRange(events);

                var periods = await _context.MacrocyclePeriods.Where(p => p.MacrocycleId == macrocycleId).ToListAsync();
                _context.MacrocyclePeriods.RemoveRange(periods);

                var mesocycles = await _context.Mesocycles.Where(m => m.MacrocycleId == macrocycleId).ToListAsync();
                _context.Mesocycles.RemoveRange(mesocycles);

                var microcycles = await _context.Microcycles.Where(m => m.MacrocycleId == macrocycleId).ToListAsync();
                _context.Microcycles.RemoveRange(microcycles);

                _context.Macrocycles.Remove(macrocycle);
                await _context.SaveChangesAsync();
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error en DeleteAsync: {ex.Message}");
                return false;
            }
        }

        public async Task<MacrocycleEvent> AddEventAsync(MacrocycleEvent macrocycleEvent)
        {
            await _context.MacrocycleEvents.AddAsync(macrocycleEvent);
            await _context.SaveChangesAsync();
            return macrocycleEvent;
        }

        public async Task<bool> UpdateEventAsync(MacrocycleEvent macrocycleEvent)
        {
            try
            {
                _context.MacrocycleEvents.Update(macrocycleEvent);
                await _context.SaveChangesAsync();
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error en UpdateEventAsync: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> DeleteEventAsync(Guid eventId)
        {
            try
            {
                var evt = await _context.MacrocycleEvents.FirstOrDefaultAsync(e => e.MacrocycleEventId == eventId);
                if (evt == null) return false;
                _context.MacrocycleEvents.Remove(evt);
                await _context.SaveChangesAsync();
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error en DeleteEventAsync: {ex.Message}");
                return false;
            }
        }

        public async Task<Microcycle?> GetMicrocycleByIdAsync(Guid microcycleId)
        {
            return await _context.Microcycles
                .Include(m => m.MicrocycleType)
                .Include(m => m.Days)
                .FirstOrDefaultAsync(m => m.MicrocycleId == microcycleId);
        }

        public async Task<bool> UpdateMicrocycleAsync(Microcycle microcycle)
        {
            try
            {
                _context.Microcycles.Update(microcycle);
                await _context.SaveChangesAsync();
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error en UpdateMicrocycleAsync: {ex.Message}");
                return false;
            }
        }

        public async Task<List<MacrocycleSummaryDto>> GetCoachMacrocyclesAsync(Guid coachId)
        {
            return await _context.Macrocycles.AsNoTracking()
                .Include(m => m.Coach)
                .Include(m => m.Team)
                // Los que edita y el macro activo de cada atleta que entrena (en cualquier equipo).
                // Si el atleta salió del equipo del macro, quien lo hizo ya no lo ve.
                .Where(m => (m.CoachId == coachId && _context.TeamsUsers.Any(tu => tu.TeamId == m.TeamId && tu.UserId == m.AthleteId)) ||
                            (m.ArchivedAt == null && _context.TeamsUsers.Any(tu => tu.UserId == m.AthleteId && tu.Status &&
                                (_context.Teams.Any(t => t.TeamId == tu.TeamId && t.CoachId == coachId) ||
                                 _context.TeamsUsers.Any(c => c.TeamId == tu.TeamId && c.UserId == coachId && c.Status)))))
                .OrderByDescending(m => m.StartDate)
                .Select(m => new MacrocycleSummaryDto
                {
                    MacrocycleId = m.MacrocycleId,
                    Name = m.Name,
                    AthleteName = m.AthleteName,
                    AthleteId = m.AthleteId,
                    StartDate = m.StartDate,
                    EndDate = m.EndDate,
                    EventCount = m.Events.Count,
                    CoachId = m.CoachId,
                    CoachName = m.Coach != null ? m.Coach.FirstName + " " + m.Coach.LastName : "",
                    TeamId = m.TeamId,
                    TeamName = m.Team != null ? m.Team.NameTeam : "",
                    CreatedAt = m.CreatedAt,
                    ArchivedAt = m.ArchivedAt,
                    EditorName = m.Coach != null ? m.Coach.FirstName + " " + m.Coach.LastName : null
                })
                .ToListAsync();
        }

        /// <summary>ES: Macro activo del atleta (no archivado) y quién lo edita.</summary>
        public async Task<(Guid MacrocycleId, string Name, Guid CoachId, string CoachName)?> GetActiveForAthleteAsync(Guid athleteId)
        {
            // Los que ya terminaron quedan como historial: así se puede crear el de la nueva temporada.
            var today = DateTime.Today;
            await _context.Macrocycles
                .Where(m => m.AthleteId == athleteId && m.ArchivedAt == null && m.EndDate < today)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.ArchivedAt, DateTime.UtcNow));
            var m = await _context.Macrocycles.AsNoTracking()
                .Where(x => x.AthleteId == athleteId && x.ArchivedAt == null)
                .OrderByDescending(x => x.CreatedAt)
                .Select(x => new { x.MacrocycleId, x.Name, x.CoachId, First = x.Coach!.FirstName, Last = x.Coach!.LastName })
                .FirstOrDefaultAsync();
            return m == null ? null : (m.MacrocycleId, m.Name, m.CoachId, $"{m.First} {m.Last}".Trim());
        }

        public async Task<bool> ValidateNoOverlapAsync(Guid athleteId, DateTime startDate, DateTime endDate, Guid? excludeMacrocycleId = null)
        {
            // Los archivados (historial) no cuentan: solo choca con el macro activo.
            var query = _context.Macrocycles
                .Where(m => m.AthleteId == athleteId && m.ArchivedAt == null && m.StartDate < endDate && m.EndDate > startDate);

            if (excludeMacrocycleId.HasValue && excludeMacrocycleId != Guid.Empty)
                query = query.Where(m => m.MacrocycleId != excludeMacrocycleId.Value);

            return !await query.AnyAsync();
        }

        public async Task<MacrocycleEvent?> GetEventByIdAsync(Guid eventId)
        {
            return await _context.MacrocycleEvents.FirstOrDefaultAsync(e => e.MacrocycleEventId == eventId);
        }

        public async Task DeletePeriodsAsync(Guid macrocycleId)
        {
            var periods = await _context.MacrocyclePeriods.Where(p => p.MacrocycleId == macrocycleId).ToListAsync();
            _context.MacrocyclePeriods.RemoveRange(periods);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteMesocyclesAsync(Guid macrocycleId)
        {
            var mesocycles = await _context.Mesocycles.Where(m => m.MacrocycleId == macrocycleId).ToListAsync();
            _context.Mesocycles.RemoveRange(mesocycles);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteMicrocyclesAsync(Guid macrocycleId)
        {
            // Los MicrocycleDays se eliminan en cascada por la relación configurada en el modelo
            var microcycles = await _context.Microcycles.Where(m => m.MacrocycleId == macrocycleId).ToListAsync();
            _context.Microcycles.RemoveRange(microcycles);
            await _context.SaveChangesAsync();
        }

        public async Task<HashSet<Guid>> GetMicrocycleIdsWithSessionsAsync(Guid macrocycleId)
        {
            var ids = await _context.TrainingSessions.AsNoTracking()
                .Where(t => t.Microcycle != null && t.Microcycle.MacrocycleId == macrocycleId)
                .Select(t => t.MicrocycleId)
                .Distinct()
                .ToListAsync();
            return ids.ToHashSet();
        }

        public async Task RemoveMicrocyclesAsync(IEnumerable<Microcycle> microcycles)
        {
            var list = microcycles.ToList();
            if (list.Count == 0) return;
            _context.Microcycles.RemoveRange(list);
            await _context.SaveChangesAsync();
        }

        public Task SaveChangesAsync() => _context.SaveChangesAsync();

        public Task<MacrocyclePeriod?> GetPeriodByIdAsync(Guid periodId) =>
            _context.MacrocyclePeriods.FirstOrDefaultAsync(p => p.MacrocyclePeriodId == periodId);

        public Task<Mesocycle?> GetMesocycleByIdAsync(Guid mesocycleId) =>
            _context.Mesocycles.FirstOrDefaultAsync(m => m.MesocycleId == mesocycleId);

        public async Task AddPeriodsAsync(IEnumerable<MacrocyclePeriod> periods)
        {
            await _context.MacrocyclePeriods.AddRangeAsync(periods);
            await _context.SaveChangesAsync();
        }

        public async Task AddMesocyclesAsync(IEnumerable<Mesocycle> mesocycles)
        {
            await _context.Mesocycles.AddRangeAsync(mesocycles);
            await _context.SaveChangesAsync();
        }

        public async Task AddMicrocyclesAsync(IEnumerable<Microcycle> microcycles)
        {
            await _context.Microcycles.AddRangeAsync(microcycles);
            await _context.SaveChangesAsync();
        }

        public async Task<List<MicrocycleDay>> GetMicycleDaysAsync(Guid microcycleId)
        {
            return await _context.MicrocycleDays.AsNoTracking()
                .Where(d => d.MicrocycleId == microcycleId)
                .OrderBy(d => d.DayOfWeek)
                .ToListAsync();
        }

        public async Task SaveMicycleDaysAsync(Guid microcycleId, List<MicrocycleDay> days)
        {
            // Eliminar días previos del microciclo
            var existing = await _context.MicrocycleDays
                .Where(d => d.MicrocycleId == microcycleId)
                .ToListAsync();
            _context.MicrocycleDays.RemoveRange(existing);

            // Insertar los nuevos
            if (days.Any())
                await _context.MicrocycleDays.AddRangeAsync(days);

            await _context.SaveChangesAsync();
        }
    }
}




