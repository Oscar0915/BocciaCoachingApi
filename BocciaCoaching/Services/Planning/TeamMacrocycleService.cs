using System.Text.Json;
using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Macrocycle;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Interfaces;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Planning
{
    public interface ITeamMacrocycleService
    {
        Task<ResponseContract<List<TeamMacrocycleSummaryDto>>> ListAsync(Guid userId, bool isAdmin, Guid teamId, CancellationToken ct = default);
        Task<ResponseContract<TeamMacrocycleDto>> GetAsync(Guid userId, bool isAdmin, Guid id, CancellationToken ct = default);
        Task<ResponseContract<TeamMacrocycleDto>> CreateAsync(Guid userId, bool isAdmin, SaveTeamMacrocycleDto dto, CancellationToken ct = default);
        Task<ResponseContract<TeamMacrocycleDto>> UpdateAsync(Guid userId, bool isAdmin, Guid id, SaveTeamMacrocycleDto dto, CancellationToken ct = default);
        Task<ResponseContract<bool>> DeleteAsync(Guid userId, bool isAdmin, Guid id, CancellationToken ct = default);
        Task<ResponseContract<TeamMacrocycleGenerateResultDto>> GenerateAsync(Guid userId, bool isAdmin, Guid id, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Macrociclo general del equipo. El entrenador arma el calendario de la temporada con
    /// todos los eventos (competencias locales, regionales, nacionales e internacionales,
    /// concentraciones, evaluaciones…) y marca qué atletas van a cada uno. "Generar" crea el
    /// macrociclo individual de cada atleta con sus eventos (o sincroniza el que ya tiene).
    /// </summary>
    public sealed class TeamMacrocycleService(
        ApplicationDbContext context,
        IMacrocycleService macrocycles,
        Notifications.INotifier notifier,
        ILogger<TeamMacrocycleService> logger) : ITeamMacrocycleService
    {
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        private static readonly HashSet<string> Levels = new(StringComparer.OrdinalIgnoreCase)
            { "local", "regional", "nacional", "internacional" };

        private static readonly HashSet<string> EventTypes = new(StringComparer.OrdinalIgnoreCase)
            { "competencia", "concentracion", "evaluacion", "descanso", "campus", "controlTecnico", "intercambio", "otro" };

        // ══════════════════════════════════════════════════════════════
        // CONSULTAS
        // ══════════════════════════════════════════════════════════════

        public async Task<ResponseContract<List<TeamMacrocycleSummaryDto>>> ListAsync(
            Guid userId, bool isAdmin, Guid teamId, CancellationToken ct = default)
        {
            if (!isAdmin && !await IsCoachOfTeamAsync(userId, teamId, ct))
                return ResponseContract<List<TeamMacrocycleSummaryDto>>.Forbidden("Solo el entrenador del equipo puede ver su macrociclo general.");

            var rows = await context.TeamMacrocycles.AsNoTracking()
                .Where(t => t.TeamId == teamId)
                .OrderByDescending(t => t.StartDate)
                .Select(t => new
                {
                    t.TeamMacrocycleId, t.Name, t.StartDate, t.EndDate, t.AthleteIdsJson, t.GeneratedAt,
                    Events = t.Events.Count,
                    Links = t.Links.Count,
                })
                .ToListAsync(ct);

            return ResponseContract<List<TeamMacrocycleSummaryDto>>.Ok(rows.Select(r => new TeamMacrocycleSummaryDto
            {
                TeamMacrocycleId = r.TeamMacrocycleId,
                Name = r.Name,
                StartDate = r.StartDate,
                EndDate = r.EndDate,
                AthleteCount = Ids(r.AthleteIdsJson).Count,
                EventCount = r.Events,
                GeneratedCount = r.Links,
                GeneratedAt = r.GeneratedAt,
            }).ToList());
        }

        public async Task<ResponseContract<TeamMacrocycleDto>> GetAsync(Guid userId, bool isAdmin, Guid id, CancellationToken ct = default)
        {
            var entity = await LoadAsync(id, tracking: false, ct);
            if (entity is null) return ResponseContract<TeamMacrocycleDto>.NotFound("El macrociclo general no existe.");
            if (!isAdmin && !await IsCoachOfTeamAsync(userId, entity.TeamId, ct))
                return ResponseContract<TeamMacrocycleDto>.Forbidden("Solo el entrenador del equipo puede ver su macrociclo general.");
            return ResponseContract<TeamMacrocycleDto>.Ok(await MapAsync(entity, ct));
        }

        // ══════════════════════════════════════════════════════════════
        // CREAR / EDITAR / BORRAR
        // ══════════════════════════════════════════════════════════════

        public async Task<ResponseContract<TeamMacrocycleDto>> CreateAsync(
            Guid userId, bool isAdmin, SaveTeamMacrocycleDto dto, CancellationToken ct = default)
        {
            if (!isAdmin && !await IsCoachOfTeamAsync(userId, dto.TeamId, ct))
                return ResponseContract<TeamMacrocycleDto>.Forbidden("Solo el entrenador del equipo puede crear su macrociclo general.");
            var error = await ValidateAsync(dto, ct);
            if (error != null) return ResponseContract<TeamMacrocycleDto>.Invalid(error);

            var entity = new TeamMacrocycle { TeamId = dto.TeamId, CoachId = userId, CreatedAt = DateTime.UtcNow };
            Apply(entity, dto);
            context.TeamMacrocycles.Add(entity);
            await context.SaveChangesAsync(ct);
            return ResponseContract<TeamMacrocycleDto>.Ok(await MapAsync(entity, ct), "Macrociclo general creado");
        }

        public async Task<ResponseContract<TeamMacrocycleDto>> UpdateAsync(
            Guid userId, bool isAdmin, Guid id, SaveTeamMacrocycleDto dto, CancellationToken ct = default)
        {
            var entity = await LoadAsync(id, tracking: true, ct);
            if (entity is null) return ResponseContract<TeamMacrocycleDto>.NotFound("El macrociclo general no existe.");
            if (!isAdmin && !await IsCoachOfTeamAsync(userId, entity.TeamId, ct))
                return ResponseContract<TeamMacrocycleDto>.Forbidden("Solo el entrenador del equipo puede editar su macrociclo general.");
            dto.TeamId = entity.TeamId;
            var error = await ValidateAsync(dto, ct);
            if (error != null) return ResponseContract<TeamMacrocycleDto>.Invalid(error);

            Apply(entity, dto);
            entity.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            return ResponseContract<TeamMacrocycleDto>.Ok(await MapAsync(entity, ct),
                entity.Links.Count > 0
                    ? "Guardado. Pulsa \"Generar\" para llevar los cambios a los macrociclos de los atletas."
                    : "Macrociclo general guardado");
        }

        public async Task<ResponseContract<bool>> DeleteAsync(Guid userId, bool isAdmin, Guid id, CancellationToken ct = default)
        {
            var entity = await LoadAsync(id, tracking: true, ct);
            if (entity is null) return ResponseContract<bool>.NotFound("El macrociclo general no existe.");
            if (!isAdmin && !await IsCoachOfTeamAsync(userId, entity.TeamId, ct))
                return ResponseContract<bool>.Forbidden("Solo el entrenador del equipo puede borrar su macrociclo general.");

            // Los macrociclos individuales se conservan; sus eventos quedan como propios del atleta.
            var eventIds = entity.Events.Select(e => e.TeamMacrocycleEventId).ToList();
            await context.MacrocycleEvents
                .Where(e => e.TeamEventId != null && eventIds.Contains(e.TeamEventId.Value))
                .ExecuteUpdateAsync(s => s.SetProperty(e => e.TeamEventId, (Guid?)null), ct);

            context.TeamMacrocycleLinks.RemoveRange(entity.Links);
            context.TeamMacrocycleEvents.RemoveRange(entity.Events);
            context.TeamMacrocycles.Remove(entity);
            await context.SaveChangesAsync(ct);
            return ResponseContract<bool>.Ok(true, "Macrociclo general eliminado. Los macrociclos de los atletas se conservan.");
        }

        private void Apply(TeamMacrocycle entity, SaveTeamMacrocycleDto dto)
        {
            entity.Name = dto.Name.Trim();
            entity.StartDate = dto.StartDate.Date;
            entity.EndDate = dto.EndDate.Date;
            entity.Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim();
            entity.PlanningModel = string.IsNullOrWhiteSpace(dto.PlanningModel) ? null : dto.PlanningModel.Trim();
            var athletes = dto.AthleteIds.Distinct().ToList();
            entity.AthleteIdsJson = JsonSerializer.Serialize(athletes, Json);

            var byId = entity.Events.ToDictionary(e => e.TeamMacrocycleEventId);
            var keep = new HashSet<Guid>();
            foreach (var e in dto.Events)
            {
                TeamMacrocycleEvent target;
                if (e.TeamMacrocycleEventId is { } eid && byId.TryGetValue(eid, out var existing))
                {
                    target = existing;
                }
                else
                {
                    target = new TeamMacrocycleEvent { TeamMacrocycleId = entity.TeamMacrocycleId };
                    entity.Events.Add(target);
                    // La clave ya viene asignada (Guid.NewGuid): sin Add explícito EF lo tomaría
                    // como existente y haría un UPDATE que no afecta filas (error de concurrencia).
                    if (context.Entry(entity).State != EntityState.Added)
                        context.TeamMacrocycleEvents.Add(target);
                }
                keep.Add(target.TeamMacrocycleEventId);
                target.Name = e.Name.Trim();
                target.Type = e.Type.Trim();
                target.Level = string.IsNullOrWhiteSpace(e.Level) ? null : e.Level.Trim().ToLowerInvariant();
                target.StartDate = e.StartDate.Date;
                target.EndDate = e.EndDate.Date;
                target.PlaceCode = BocciaCoaching.Services.Geo.GeoCatalog.CleanCode(e.PlaceCode);
                target.Location = string.IsNullOrWhiteSpace(e.Location)
                    ? BocciaCoaching.Services.Geo.GeoCatalog.DisplayOf(target.PlaceCode)
                    : e.Location.Trim();
                target.Notes = string.IsNullOrWhiteSpace(e.Notes) ? null : e.Notes.Trim();
                // Solo atletas del macrociclo general; si van todos, se guarda vacío.
                var ids = e.AthleteIds.Distinct().Where(athletes.Contains).ToList();
                target.AthleteIdsJson = JsonSerializer.Serialize(ids.Count == athletes.Count ? new List<Guid>() : ids, Json);
            }
            foreach (var removed in entity.Events.Where(e => !keep.Contains(e.TeamMacrocycleEventId)).ToList())
            {
                entity.Events.Remove(removed);
                if (context.Entry(removed).State != EntityState.Detached) context.TeamMacrocycleEvents.Remove(removed);
            }
        }

        private async Task<string?> ValidateAsync(SaveTeamMacrocycleDto dto, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(dto.Name)) return "Escribe el nombre del macrociclo general.";
            if (dto.EndDate.Date <= dto.StartDate.Date) return "La fecha de fin debe ser posterior a la de inicio.";
            if ((dto.EndDate - dto.StartDate).TotalDays > 800) return "El macrociclo no puede durar más de dos años.";
            if (dto.AthleteIds.Count == 0) return "Selecciona al menos un atleta.";

            var teamAthletes = await TeamAthleteIdsAsync(dto.TeamId, ct);
            if (dto.AthleteIds.Any(a => !teamAthletes.Contains(a)))
                return "Hay atletas que no pertenecen al equipo.";

            foreach (var e in dto.Events)
            {
                var label = string.IsNullOrWhiteSpace(e.Name) ? "Un evento" : $"El evento \"{e.Name.Trim()}\"";
                if (string.IsNullOrWhiteSpace(e.Name)) return "Todos los eventos deben tener nombre.";
                if (!EventTypes.Contains(e.Type ?? "")) return $"{label} tiene un tipo no válido.";
                if (!string.IsNullOrWhiteSpace(e.Level) && !Levels.Contains(e.Level.Trim()))
                    return $"{label}: el alcance debe ser local, regional, nacional o internacional.";
                if (e.EndDate.Date < e.StartDate.Date) return $"{label} termina antes de empezar.";
                if (e.EndDate.Date < dto.StartDate.Date || e.StartDate.Date > dto.EndDate.Date)
                    return $"{label} está fuera de las fechas del macrociclo.";
            }
            return null;
        }

        // ══════════════════════════════════════════════════════════════
        // GENERAR LOS MACROCICLOS INDIVIDUALES
        // ══════════════════════════════════════════════════════════════

        public async Task<ResponseContract<TeamMacrocycleGenerateResultDto>> GenerateAsync(
            Guid userId, bool isAdmin, Guid id, CancellationToken ct = default)
        {
            var entity = await LoadAsync(id, tracking: true, ct);
            if (entity is null) return ResponseContract<TeamMacrocycleGenerateResultDto>.NotFound("El macrociclo general no existe.");
            if (!isAdmin && !await IsCoachOfTeamAsync(userId, entity.TeamId, ct))
                return ResponseContract<TeamMacrocycleGenerateResultDto>.Forbidden("Solo el entrenador del equipo puede generar los macrociclos.");

            var athletes = Ids(entity.AthleteIdsJson);
            var names = await context.Users.AsNoTracking()
                .Where(u => athletes.Contains(u.UserId))
                .Select(u => new { u.UserId, Name = ((u.FirstName ?? "") + " " + (u.LastName ?? "")).Trim() })
                .ToDictionaryAsync(u => u.UserId, u => u.Name, ct);

            var result = new TeamMacrocycleGenerateResultDto();
            foreach (var athleteId in athletes)
            {
                var name = names.GetValueOrDefault(athleteId, "Atleta");
                var item = new TeamMacrocycleGenerateItemDto { AthleteId = athleteId, AthleteName = name };
                result.Items.Add(item);
                try
                {
                    var events = entity.Events
                        .Where(e => { var ids = Ids(e.AthleteIdsJson); return ids.Count == 0 || ids.Contains(athleteId); })
                        .OrderBy(e => e.StartDate)
                        .ToList();

                    var link = entity.Links.FirstOrDefault(l => l.AthleteId == athleteId);
                    var linkedExists = link != null && await context.Macrocycles.AnyAsync(m => m.MacrocycleId == link.MacrocycleId, ct);

                    // Macrociclo del atleta creado desde este general pero sin vínculo (p. ej. una
                    // generación anterior que se interrumpió): se reutiliza en vez de chocar por fechas.
                    if (!linkedExists)
                    {
                        var weekStart = entity.StartDate.Date.AddDays(-(((int)entity.StartDate.DayOfWeek + 6) % 7));
                        var orphanId = await context.Macrocycles.AsNoTracking()
                            .Where(m => m.AthleteId == athleteId && m.TeamId == entity.TeamId && m.Name == entity.Name
                                        && m.StartDate.Date == weekStart && m.EndDate.Date == entity.EndDate.Date)
                            .Select(m => (Guid?)m.MacrocycleId)
                            .FirstOrDefaultAsync(ct);
                        if (orphanId is { } adopt)
                        {
                            if (link != null)
                            {
                                entity.Links.Remove(link);
                                context.TeamMacrocycleLinks.Remove(link);
                            }
                            link = new TeamMacrocycleLink
                            {
                                TeamMacrocycleId = entity.TeamMacrocycleId,
                                AthleteId = athleteId,
                                MacrocycleId = adopt,
                                SyncedAt = DateTime.UtcNow,
                            };
                            context.TeamMacrocycleLinks.Add(link);
                            entity.Links.Add(link);
                            await context.SaveChangesAsync(ct);
                            linkedExists = true;
                        }
                    }

                    // Un macro por atleta: si su macro lo edita otro entrenador (o está archivado), el
                    // general del equipo no lo toca; ese entrenador recibe los eventos como solicitud.
                    if (linkedExists)
                    {
                        var target = await context.Macrocycles.AsNoTracking()
                            .Where(m => m.MacrocycleId == link!.MacrocycleId)
                            .Select(m => new { m.CoachId, m.ArchivedAt, First = m.Coach!.FirstName, Last = m.Coach!.LastName })
                            .FirstAsync(ct);
                        if (target.ArchivedAt != null || target.CoachId != entity.CoachId)
                        {
                            item.MacrocycleId = link!.MacrocycleId;
                            item.Action = "omitido";
                            item.Message = target.ArchivedAt != null
                                ? "Su macro está archivado."
                                : $"Su macro lo edita {$"{target.First} {target.Last}".Trim()}: envíale una solicitud de cambio desde el macro del atleta.";
                            result.Skipped++;
                            continue;
                        }
                    }

                    if (linkedExists)
                    {
                        var sync = await macrocycles.SyncTeamEventsAsync(link!.MacrocycleId, events.Select(ToMacroEvent).ToList());
                        item.MacrocycleId = link.MacrocycleId;
                        if (!sync.Success)
                        {
                            item.Action = "omitido";
                            item.Message = sync.Message;
                            result.Skipped++;
                            continue;
                        }
                        var (added, updated, removed, skipped) = sync.Data;
                        link.SyncedAt = DateTime.UtcNow;
                        await context.SaveChangesAsync(ct);
                        if (added + updated + removed == 0)
                        {
                            item.Action = "sin_cambios";
                            item.Message = "Ya estaba al día.";
                        }
                        else
                        {
                            item.Action = "actualizado";
                            item.Message = $"{added} nuevos, {updated} modificados y {removed} quitados.";
                            result.Updated++;
                            await notifier.MacrocycleAssignedAsync(link.MacrocycleId, userId, updated: true, ct);
                        }
                        if (skipped.Count > 0) item.Message += " " + string.Join(" ", skipped);
                        continue;
                    }

                    var created = await macrocycles.CreateMacrocycle(new CreateMacrocycleDto
                    {
                        AthleteId = athleteId,
                        AthleteName = name,
                        Name = entity.Name,
                        StartDate = entity.StartDate,
                        EndDate = entity.EndDate,
                        Notes = entity.Notes,
                        CoachId = entity.CoachId,
                        TeamId = entity.TeamId,
                        PlanningModel = entity.PlanningModel,
                        Events = events.Select(e => new CreateMacrocycleEventDto
                        {
                            Name = e.Name,
                            Type = e.Type,
                            Level = e.Level,
                            StartDate = e.StartDate,
                            EndDate = e.EndDate,
                            Location = e.Location,
                            PlaceCode = e.PlaceCode,
                            Notes = e.Notes,
                            TeamEventId = e.TeamMacrocycleEventId,
                        }).ToList(),
                    });
                    if (!created.Success || created.Data is null)
                    {
                        item.Action = "omitido";
                        item.Message = created.Message;
                        result.Skipped++;
                        continue;
                    }

                    if (link != null)
                    {
                        entity.Links.Remove(link);
                        context.TeamMacrocycleLinks.Remove(link);
                    }
                    var newLink = new TeamMacrocycleLink
                    {
                        TeamMacrocycleId = entity.TeamMacrocycleId,
                        AthleteId = athleteId,
                        MacrocycleId = created.Data.MacrocycleId,
                        SyncedAt = DateTime.UtcNow,
                    };
                    // Add explícito: con la clave ya asignada, agregarlo solo a la colección hacía
                    // que EF intentara un UPDATE y fallara al crear el macrociclo del siguiente atleta.
                    context.TeamMacrocycleLinks.Add(newLink);
                    entity.Links.Add(newLink);
                    await context.SaveChangesAsync(ct);
                    item.MacrocycleId = created.Data.MacrocycleId;
                    item.Action = "creado";
                    item.Message = $"Macrociclo creado con {events.Count} {(events.Count == 1 ? "evento" : "eventos")}.";
                    result.Created++;
                    await notifier.MacrocycleAssignedAsync(created.Data.MacrocycleId, userId, updated: false, ct);
                }
                catch (Exception e)
                {
                    logger.LogError(e, "Error al generar el macrociclo de {Athlete} desde {Team}", athleteId, id);
                    item.Action = "omitido";
                    item.Message = "No se pudo generar su macrociclo.";
                    result.Skipped++;
                    // Que un cambio pendiente que falló no arrastre a los demás atletas.
                    foreach (var entry in context.ChangeTracker.Entries()
                                 .Where(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                                 .Where(x => x.Entity is not TeamMacrocycle)
                                 .ToList())
                        entry.State = EntityState.Detached;
                }
            }

            entity.GeneratedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);

            var message = $"{result.Created} creados, {result.Updated} actualizados" +
                          (result.Skipped > 0 ? $", {result.Skipped} omitidos" : "") + ".";
            return ResponseContract<TeamMacrocycleGenerateResultDto>.Ok(result, message);
        }

        private static MacrocycleEvent ToMacroEvent(TeamMacrocycleEvent e) => new()
        {
            Name = e.Name,
            Type = e.Type,
            Level = e.Level,
            StartDate = e.StartDate,
            EndDate = e.EndDate,
            Location = e.Location,
            PlaceCode = e.PlaceCode,
            Notes = e.Notes,
            TeamEventId = e.TeamMacrocycleEventId,
        };

        // ══════════════════════════════════════════════════════════════
        // UTILIDADES
        // ══════════════════════════════════════════════════════════════

        private Task<TeamMacrocycle?> LoadAsync(Guid id, bool tracking, CancellationToken ct)
        {
            var q = context.TeamMacrocycles.Include(t => t.Events).Include(t => t.Links).AsQueryable();
            if (!tracking) q = q.AsNoTracking();
            return q.FirstOrDefaultAsync(t => t.TeamMacrocycleId == id, ct);
        }

        private async Task<TeamMacrocycleDto> MapAsync(TeamMacrocycle entity, CancellationToken ct)
        {
            var athletes = Ids(entity.AthleteIdsJson);
            var users = await context.Users.AsNoTracking()
                .Where(u => athletes.Contains(u.UserId))
                .Select(u => new { u.UserId, Name = ((u.FirstName ?? "") + " " + (u.LastName ?? "")).Trim(), u.Category })
                .ToDictionaryAsync(u => u.UserId, ct);

            var events = entity.Events.OrderBy(e => e.StartDate).Select(e => new TeamMacrocycleEventDto
            {
                TeamMacrocycleEventId = e.TeamMacrocycleEventId,
                Name = e.Name,
                Type = e.Type,
                Level = e.Level,
                StartDate = e.StartDate,
                EndDate = e.EndDate,
                Location = e.Location,
                PlaceCode = e.PlaceCode,
                Notes = e.Notes,
                AthleteIds = Ids(e.AthleteIdsJson),
            }).ToList();

            return new TeamMacrocycleDto
            {
                TeamMacrocycleId = entity.TeamMacrocycleId,
                TeamId = entity.TeamId,
                CoachId = entity.CoachId,
                Name = entity.Name,
                StartDate = entity.StartDate,
                EndDate = entity.EndDate,
                Notes = entity.Notes,
                PlanningModel = entity.PlanningModel,
                GeneratedAt = entity.GeneratedAt,
                UpdatedAt = entity.UpdatedAt,
                Events = events,
                Athletes = athletes.Select(a =>
                {
                    users.TryGetValue(a, out var u);
                    var link = entity.Links.FirstOrDefault(l => l.AthleteId == a);
                    return new TeamMacrocycleAthleteDto
                    {
                        AthleteId = a,
                        AthleteName = u?.Name ?? "Atleta",
                        Category = u?.Category,
                        MacrocycleId = link?.MacrocycleId,
                        SyncedAt = link?.SyncedAt,
                        EventCount = events.Count(e => e.AthleteIds.Count == 0 || e.AthleteIds.Contains(a)),
                    };
                }).OrderBy(a => a.AthleteName).ToList(),
            };
        }

        private static List<Guid> Ids(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new();
            try { return JsonSerializer.Deserialize<List<Guid>>(json, Json) ?? new(); }
            catch (JsonException) { return new(); }
        }

        private async Task<HashSet<Guid>> TeamAthleteIdsAsync(Guid teamId, CancellationToken ct) =>
            (await context.TeamsUsers.AsNoTracking()
                .Where(tu => tu.TeamId == teamId && tu.Status && tu.User!.UserRoles!.Any(ur => ur.RolId == RoleIds.Athlete))
                .Select(tu => tu.UserId)
                .ToListAsync(ct)).ToHashSet();

        private Task<bool> IsCoachOfTeamAsync(Guid userId, Guid teamId, CancellationToken ct) =>
            context.Teams.AnyAsync(t => t.TeamId == teamId &&
                (t.CoachId == userId ||
                 context.TeamsUsers.Any(c => c.TeamId == teamId && c.UserId == userId && c.Status &&
                                             c.User!.UserRoles!.Any(ur => ur.RolId == RoleIds.Coach))), ct);
    }
}
