using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Session;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Training
{
    public interface ITrainingRulesService
    {
        Task<ResponseContract<TeamTrainingSettingsDto>> GetAsync(Guid userId, bool isAdmin, Guid teamId, CancellationToken ct = default);
        Task<ResponseContract<TeamTrainingSettingsDto>> SaveAsync(Guid userId, bool isAdmin, Guid teamId, TeamTrainingSettingsDto dto, CancellationToken ct = default);

        Task<ResponseContract<bool>> AddBlockAsync(Guid userId, bool isAdmin, Guid sessionId, SaveSessionBlockDto dto, CancellationToken ct = default);
        Task<ResponseContract<bool>> UpdateBlockAsync(Guid userId, bool isAdmin, Guid partId, SaveSessionBlockDto dto, CancellationToken ct = default);
        Task<ResponseContract<bool>> DeleteBlockAsync(Guid userId, bool isAdmin, Guid partId, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Reglas del equipo para las sesiones (ubicación en el escenario, fotos obligatorias,
    /// velocidad según el VPM) y bloques (componentes) de cada sesión: el entrenador puede crear
    /// bloques propios además de Propulsión, SAREMAS+, 2x1 y Escenarios.
    /// </summary>
    public sealed class TrainingRulesService(ApplicationDbContext context, ILogger<TrainingRulesService> logger) : ITrainingRulesService
    {
        // ══════════════════════════════════════════════════════════════
        // REGLAS DEL EQUIPO
        // ══════════════════════════════════════════════════════════════

        public async Task<ResponseContract<TeamTrainingSettingsDto>> GetAsync(Guid userId, bool isAdmin, Guid teamId, CancellationToken ct = default)
        {
            if (!isAdmin && !await IsTeamMemberAsync(userId, teamId, ct))
                return ResponseContract<TeamTrainingSettingsDto>.Forbidden("No perteneces a este equipo.");
            var row = await context.TeamTrainingSettings.AsNoTracking().FirstOrDefaultAsync(s => s.TeamId == teamId, ct);
            return ResponseContract<TeamTrainingSettingsDto>.Ok(Map(row ?? new TeamTrainingSettings { TeamId = teamId }));
        }

        public async Task<ResponseContract<TeamTrainingSettingsDto>> SaveAsync(
            Guid userId, bool isAdmin, Guid teamId, TeamTrainingSettingsDto dto, CancellationToken ct = default)
        {
            if (!isAdmin && !await IsCoachOfTeamAsync(userId, teamId, ct))
                return ResponseContract<TeamTrainingSettingsDto>.Forbidden("Solo el entrenador del equipo puede cambiar sus reglas.");
            if (dto.RequireLocation && (dto.VenueLatitude is null || dto.VenueLongitude is null))
                return ResponseContract<TeamTrainingSettingsDto>.Invalid("Marca la ubicación del escenario para exigirla.");
            if (dto.VenueLatitude is < -90 or > 90 || dto.VenueLongitude is < -180 or > 180)
                return ResponseContract<TeamTrainingSettingsDto>.Invalid("La ubicación del escenario no es válida.");
            if (dto.VenueRadiusMeters < 20 || dto.VenueRadiusMeters > 5000)
                return ResponseContract<TeamTrainingSettingsDto>.Invalid("El radio debe estar entre 20 y 5000 metros.");
            if (dto.ThrowsPerSet is < 0 or > 100)
                return ResponseContract<TeamTrainingSettingsDto>.Invalid("Los lanzamientos por tanda deben estar entre 1 y 100 (0 = sin dividir).");
            if (dto.RequirePhotos && (dto.MinPhotos < 1 || dto.MinPhotos > 4))
                return ResponseContract<TeamTrainingSettingsDto>.Invalid("Las fotos obligatorias deben ser entre 1 y 4.");

            var row = await context.TeamTrainingSettings.FirstOrDefaultAsync(s => s.TeamId == teamId, ct);
            if (row is null)
            {
                row = new TeamTrainingSettings { TeamId = teamId };
                context.TeamTrainingSettings.Add(row);
            }
            row.RequireLocation = dto.RequireLocation;
            row.VenueName = string.IsNullOrWhiteSpace(dto.VenueName) ? null : dto.VenueName.Trim();
            row.VenueLatitude = dto.VenueLatitude;
            row.VenueLongitude = dto.VenueLongitude;
            row.VenueRadiusMeters = dto.VenueRadiusMeters;
            row.RequirePhotos = dto.RequirePhotos;
            row.MinPhotos = Math.Clamp(dto.MinPhotos, 1, 4);
            row.EnforcePace = dto.EnforcePace;
            row.ThrowsPerSet = dto.ThrowsPerSet is > 0 ? dto.ThrowsPerSet : null;
            row.UpdatedById = userId;
            row.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            return ResponseContract<TeamTrainingSettingsDto>.Ok(Map(row), "Reglas de entrenamiento guardadas");
        }

        private static TeamTrainingSettingsDto Map(TeamTrainingSettings s) => new()
        {
            TeamId = s.TeamId,
            RequireLocation = s.RequireLocation,
            VenueName = s.VenueName,
            VenueLatitude = s.VenueLatitude,
            VenueLongitude = s.VenueLongitude,
            VenueRadiusMeters = s.VenueRadiusMeters,
            RequirePhotos = s.RequirePhotos,
            MinPhotos = s.MinPhotos,
            EnforcePace = s.EnforcePace,
            ThrowsPerSet = s.ThrowsPerSet,
            UpdatedAt = s.UpdatedAt == default ? null : s.UpdatedAt,
        };

        // ══════════════════════════════════════════════════════════════
        // BLOQUES DE LA SESIÓN
        // ══════════════════════════════════════════════════════════════

        public async Task<ResponseContract<bool>> AddBlockAsync(
            Guid userId, bool isAdmin, Guid sessionId, SaveSessionBlockDto dto, CancellationToken ct = default)
        {
            var name = (dto.Name ?? "").Trim();
            if (name.Length is 0 or > 80) return ResponseContract<bool>.Invalid("El nombre del bloque debe tener entre 1 y 80 caracteres.");

            var session = await context.TrainingSessions
                .Include(s => s.Parts)
                .Include(s => s.Microcycle!).ThenInclude(m => m.Macrocycle)
                .FirstOrDefaultAsync(s => s.TrainingSessionId == sessionId, ct);
            if (session is null) return ResponseContract<bool>.NotFound("La sesión no existe.");
            if (!isAdmin && !await CanManageAsync(userId, session.Microcycle?.Macrocycle, ct))
                return ResponseContract<bool>.Forbidden("Solo el entrenador del atleta puede editar la sesión.");
            if (session.Parts.Any(p => p.Name.Trim().Equals(name, StringComparison.OrdinalIgnoreCase)))
                return ResponseContract<bool>.Invalid($"La sesión ya tiene un bloque \"{name}\".");

            var order = dto.Order ?? (session.Parts.Count == 0 ? 1 : session.Parts.Max(p => p.Order) + 1);
            context.SessionParts.Add(new SessionPart
            {
                SessionPartId = Guid.NewGuid(),
                TrainingSessionId = sessionId,
                Name = name,
                Order = order,
                CreatedAt = DateTime.Now,
            });
            await context.SaveChangesAsync(ct);
            return ResponseContract<bool>.Ok(true, $"Bloque \"{name}\" creado");
        }

        public async Task<ResponseContract<bool>> UpdateBlockAsync(
            Guid userId, bool isAdmin, Guid partId, SaveSessionBlockDto dto, CancellationToken ct = default)
        {
            var part = await LoadPartAsync(partId, ct);
            if (part is null) return ResponseContract<bool>.NotFound("El bloque no existe.");
            if (!isAdmin && !await CanManageAsync(userId, part.TrainingSession?.Microcycle?.Macrocycle, ct))
                return ResponseContract<bool>.Forbidden("Solo el entrenador del atleta puede editar la sesión.");
            var name = (dto.Name ?? "").Trim();
            if (name.Length is 0 or > 80) return ResponseContract<bool>.Invalid("El nombre del bloque debe tener entre 1 y 80 caracteres.");
            part.Name = name;
            if (dto.Order is { } order) part.Order = order;
            await context.SaveChangesAsync(ct);
            return ResponseContract<bool>.Ok(true, "Bloque actualizado");
        }

        public async Task<ResponseContract<bool>> DeleteBlockAsync(Guid userId, bool isAdmin, Guid partId, CancellationToken ct = default)
        {
            var part = await LoadPartAsync(partId, ct);
            if (part is null) return ResponseContract<bool>.NotFound("El bloque no existe.");
            if (!isAdmin && !await CanManageAsync(userId, part.TrainingSession?.Microcycle?.Macrocycle, ct))
                return ResponseContract<bool>.Forbidden("Solo el entrenador del atleta puede editar la sesión.");
            var status = (part.TrainingSession?.Status ?? "").Trim().ToLowerInvariant();
            if (status is "en_proceso" or "terminada" or "finalizada")
                return ResponseContract<bool>.Invalid("No se puede quitar un bloque de una sesión iniciada o terminada.");
            context.SessionSections.RemoveRange(part.Sections);
            context.SessionParts.Remove(part);
            await context.SaveChangesAsync(ct);
            return ResponseContract<bool>.Ok(true, "Bloque eliminado");
        }

        private Task<SessionPart?> LoadPartAsync(Guid partId, CancellationToken ct) =>
            context.SessionParts
                .Include(p => p.Sections)
                .Include(p => p.TrainingSession!).ThenInclude(s => s.Microcycle!).ThenInclude(m => m.Macrocycle)
                .FirstOrDefaultAsync(p => p.SessionPartId == partId, ct);

        // ══════════════════════════════════════════════════════════════
        // PERMISOS
        // ══════════════════════════════════════════════════════════════

        private async Task<bool> CanManageAsync(Guid userId, Macrocycle? macro, CancellationToken ct) =>
            macro is not null && !(await context.FormerAthletesAsync(macro.TeamId, ct)).Contains(macro.AthleteId) &&
            (macro.CoachId == userId || await IsCoachOfTeamAsync(userId, macro.TeamId, ct));

        private Task<bool> IsCoachOfTeamAsync(Guid userId, Guid teamId, CancellationToken ct) =>
            context.Teams.AnyAsync(t => t.TeamId == teamId &&
                (t.CoachId == userId ||
                 context.TeamsUsers.Any(c => c.TeamId == teamId && c.UserId == userId && c.Status &&
                                             c.User!.UserRoles!.Any(ur => ur.RolId == RoleIds.Coach))), ct);

        private Task<bool> IsTeamMemberAsync(Guid userId, Guid teamId, CancellationToken ct) =>
            context.Teams.AnyAsync(t => t.TeamId == teamId &&
                (t.CoachId == userId || context.TeamsUsers.Any(c => c.TeamId == teamId && c.UserId == userId && c.Status)), ct);
    }
}
