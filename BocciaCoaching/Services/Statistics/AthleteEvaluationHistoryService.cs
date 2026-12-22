using BocciaCoaching.Data;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Sharing;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Statistics
{
    public sealed class AthleteEvaluationHistoryDto
    {
        public Guid AthleteId { get; set; }
        public string AthleteName { get; set; } = string.Empty;

        /// <summary>
        /// ES: Si lo consulta una entidad de la que el atleta ya salió: fecha de salida. Solo se incluyen las
        /// evaluaciones anteriores; lo posterior es solo del atleta.
        /// </summary>
        public DateTime? VisibleUntil { get; set; }

        /// <summary>ES: Todas sus evaluaciones (de todos los equipos en que ha estado), la más reciente primero.</summary>
        public List<AthleteHistoryEvaluationDto> Evaluations { get; set; } = new();
    }

    public sealed class AthleteHistoryEvaluationDto
    {
        public string Kind { get; set; } = string.Empty;
        public Guid Id { get; set; }
        public Guid TeamId { get; set; }
        public string? TeamName { get; set; }
        public DateTime Date { get; set; }
        public string? Description { get; set; }
        public int Throws { get; set; }
        public int Points { get; set; }
        public double? Percent { get; set; }

        /// <summary>ES: Es de un equipo que quien consulta no entrena (historial anterior del atleta).</summary>
        public bool FromOtherTeam { get; set; }
    }

    public interface IAthleteEvaluationHistoryService
    {
        Task<ResponseContract<AthleteEvaluationHistoryDto>> ListAsync(Guid me, Guid athleteId, CancellationToken ct = default);
        Task<ResponseContract<ShareEvaluationDetailDto>> DetailAsync(Guid me, Guid athleteId, string kind, Guid id, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Historial de evaluaciones de un atleta. Las evaluaciones son del atleta: cuando sale de un equipo
    /// no se borran y las ve su entrenador actual (de cualquier equipo en que esté), en solo lectura y solo con
    /// sus lanzamientos. Los entrenadores de equipos que dejó ya no lo ven.
    /// </summary>
    public sealed class AthleteEvaluationHistoryService(ApplicationDbContext context) : IAthleteEvaluationHistoryService
    {
        private static readonly string[] Kinds = { "strength", "direction", "saremas" };

        /// <summary>ES: Equipos que quien consulta entrena (dueño o entrenador invitado).</summary>
        private Task<List<Guid>> MyTeamsAsync(Guid me, CancellationToken ct) =>
            context.Teams.AsNoTracking().Where(t => t.CoachId == me).Select(t => t.TeamId)
                .Concat(context.TeamsUsers.AsNoTracking()
                    .Where(tu => tu.UserId == me && tu.User!.UserRoles!.Any(r => r.RolId == RoleIds.Coach))
                    .Select(tu => tu.TeamId))
                .Distinct()
                .ToListAsync(ct);

        /// <summary>ES: Lo ve el propio atleta o un entrenador de un equipo en el que está hoy.</summary>
        private async Task<(bool Ok, List<Guid> MyTeams, DateTime? Until)> CanSeeAsync(Guid me, Guid athleteId, CancellationToken ct)
        {
            if (me == athleteId) return (true, new List<Guid>(), null);
            var mine = await MyTeamsAsync(me, ct);
            var ok = mine.Count > 0 &&
                     await context.TeamsUsers.AsNoTracking().AnyAsync(tu => tu.UserId == athleteId && mine.Contains(tu.TeamId), ct);
            if (ok) return (true, mine, null);
            // La entidad ve a sus atletas (lo autorizaron al unirse) y, si salieron, lo anterior a su salida.
            var (orgOk, until) = await OrgAccess.AthleteHistoryCutoffAsync(context, me, athleteId, ct);
            return (orgOk, mine, until);
        }

        public async Task<ResponseContract<AthleteEvaluationHistoryDto>> ListAsync(Guid me, Guid athleteId, CancellationToken ct = default)
        {
            var (ok, mine, until) = await CanSeeAsync(me, athleteId, ct);
            if (!ok) return ResponseContract<AthleteEvaluationHistoryDto>.Forbidden("Solo el atleta, sus entrenadores actuales y su entidad ven su historial.");

            var name = await context.Users.AsNoTracking().Where(u => u.UserId == athleteId)
                .Select(u => (u.FirstName + " " + u.LastName).Trim()).FirstOrDefaultAsync(ct);
            var list = await AthleteEvaluations.ListAsync(context, athleteId, null, null, ct);
            if (until is { } cut) list = list.Where(e => e.Date <= cut).ToList();
            return ResponseContract<AthleteEvaluationHistoryDto>.Ok(new AthleteEvaluationHistoryDto
            {
                AthleteId = athleteId,
                AthleteName = name ?? "Atleta",
                VisibleUntil = until is { } u ? DateTime.SpecifyKind(u, DateTimeKind.Utc) : null,
                Evaluations = list.Select(e => new AthleteHistoryEvaluationDto
                {
                    Kind = e.Kind,
                    Id = e.Id,
                    TeamId = e.TeamId,
                    TeamName = e.TeamName,
                    Date = e.Date,
                    Description = e.Description,
                    Throws = e.Throws,
                    Points = e.Points,
                    Percent = e.Percent,
                    FromOtherTeam = me != athleteId && !mine.Contains(e.TeamId),
                }).ToList(),
            });
        }

        public async Task<ResponseContract<ShareEvaluationDetailDto>> DetailAsync(Guid me, Guid athleteId, string kind, Guid id, CancellationToken ct = default)
        {
            kind = (kind ?? string.Empty).Trim().ToLowerInvariant();
            if (!Kinds.Contains(kind)) return ResponseContract<ShareEvaluationDetailDto>.Invalid("Tipo de evaluación no válido.");
            var (ok, _, until) = await CanSeeAsync(me, athleteId, ct);
            if (!ok) return ResponseContract<ShareEvaluationDetailDto>.Forbidden("Solo el atleta, sus entrenadores actuales y su entidad ven su historial.");
            var summary = (await AthleteEvaluations.ListAsync(context, athleteId, null, new HashSet<(string, Guid)> { (kind, id) }, ct)).FirstOrDefault();
            if (summary == null) return ResponseContract<ShareEvaluationDetailDto>.NotFound("La evaluación no existe.");
            if (until is { } cut && summary.Date > cut)
                return ResponseContract<ShareEvaluationDetailDto>.Forbidden("Esa evaluación es posterior a su salida de la entidad: solo la ve el atleta.");
            var throws = await AthleteEvaluations.ThrowsAsync(context, athleteId, kind, id, ct);
            return ResponseContract<ShareEvaluationDetailDto>.Ok(new ShareEvaluationDetailDto { Summary = summary, Throws = throws });
        }
    }
}
