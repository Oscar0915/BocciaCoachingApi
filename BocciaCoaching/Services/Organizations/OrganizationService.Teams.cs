using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Services.Planning;
using BocciaCoaching.Services.Sharing;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Organizations
{
    /// <summary>ES: Equipos de la entidad y rendimiento de sus atletas.</summary>
    public sealed partial class OrganizationService
    {
        private static List<string> CategoriesOf(Team t)
        {
            var list = new List<string>();
            if (t.Bc1 == true) list.Add("BC1");
            if (t.Bc2 == true) list.Add("BC2");
            if (t.Bc3 == true) list.Add("BC3");
            if (t.Bc4 == true) list.Add("BC4");
            return list;
        }

        private async Task<List<OrgTeamSummaryDto>> TeamSummariesAsync(Guid orgId, CancellationToken ct)
        {
            var teams = await context.Teams.AsNoTracking().Where(t => t.OrganizationId == orgId && t.Status != false)
                .OrderBy(t => t.NameTeam).ToListAsync(ct);
            var coaches = await ActiveMemberIdsAsync(orgId, "coach", ct);
            var athletes = await ActiveMemberIdsAsync(orgId, "athlete", ct);
            var ids = teams.Select(t => t.TeamId).ToList();
            var counts = await context.TeamsUsers.AsNoTracking()
                .Where(tu => tu.Status && ids.Contains(tu.TeamId) && athletes.Contains(tu.UserId))
                .GroupBy(tu => tu.TeamId).Select(g => new { g.Key, Count = g.Count() })
                .ToDictionaryAsync(g => g.Key, g => g.Count, ct);
            var names = await CoachNamesAsync(teams.Select(t => t.CoachId).Where(coaches.Contains).ToList(), ct);
            return teams.Select(t => new OrgTeamSummaryDto
            {
                TeamId = t.TeamId,
                Name = t.NameTeam ?? "—",
                Categories = CategoriesOf(t),
                CoachUserId = coaches.Contains(t.CoachId) ? t.CoachId : null,
                CoachName = names.GetValueOrDefault(t.CoachId),
                Athletes = counts.GetValueOrDefault(t.TeamId),
            }).ToList();
        }

        private async Task<Dictionary<Guid, string>> CoachNamesAsync(List<Guid> ids, CancellationToken ct) =>
            await context.Users.AsNoTracking().Where(u => ids.Contains(u.UserId))
                .ToDictionaryAsync(u => u.UserId, u => Name(u.FirstName, u.LastName), ct);

        private async Task<OrgTeamDto?> TeamDtoAsync(Guid orgId, Guid teamId, CancellationToken ct)
        {
            var t = await context.Teams.AsNoTracking().FirstOrDefaultAsync(x => x.TeamId == teamId && x.OrganizationId == orgId && x.Status != false, ct);
            if (t == null) return null;
            var coaches = await ActiveMemberIdsAsync(orgId, "coach", ct);
            var athletes = await ActiveMemberIdsAsync(orgId, "athlete", ct);
            var coachName = coaches.Contains(t.CoachId)
                ? await context.Users.AsNoTracking().Where(u => u.UserId == t.CoachId).Select(u => (u.FirstName + " " + u.LastName).Trim()).FirstOrDefaultAsync(ct)
                : null;
            return new OrgTeamDto
            {
                TeamId = t.TeamId,
                Name = t.NameTeam ?? "—",
                Categories = CategoriesOf(t),
                CoachUserId = coaches.Contains(t.CoachId) ? t.CoachId : null,
                CoachName = coachName,
                Athletes = await context.TeamsUsers.AsNoTracking()
                    .Where(tu => tu.TeamId == teamId && tu.Status && athletes.Contains(tu.UserId))
                    .Select(tu => new OrgTeamAthleteDto
                    {
                        UserId = tu.UserId,
                        Name = (tu.User!.FirstName + " " + tu.User.LastName).Trim(),
                        Category = tu.User.Category,
                    })
                    .OrderBy(a => a.Name)
                    .ToListAsync(ct),
            };
        }

        public async Task<ResponseContract<List<OrgTeamDto>>> TeamsAsync(Guid userId, Guid orgId, CancellationToken ct = default)
        {
            if (await AdministeredAsync(userId, orgId, ct) == null)
                return ResponseContract<List<OrgTeamDto>>.Forbidden("No administras esta entidad.");
            return await TeamsCoreAsync(orgId, ct);
        }

        private async Task<ResponseContract<List<OrgTeamDto>>> TeamsCoreAsync(Guid orgId, CancellationToken ct)
        {
            var ids = await context.Teams.AsNoTracking().Where(t => t.OrganizationId == orgId && t.Status != false)
                .OrderBy(t => t.NameTeam).Select(t => t.TeamId).ToListAsync(ct);
            var list = new List<OrgTeamDto>();
            foreach (var id in ids)
                if (await TeamDtoAsync(orgId, id, ct) is { } dto) list.Add(dto);
            return ResponseContract<List<OrgTeamDto>>.Ok(list);
        }

        private async Task<string?> ValidateTeamAsync(Guid orgId, SaveOrgTeamDto dto, CancellationToken ct)
        {
            var name = Clean(dto.Name, 100);
            if (name == null || name.Length < 3) return "El nombre del equipo debe tener entre 3 y 100 caracteres.";
            if ((dto.Categories ?? new()).Any(c => !Categories.Contains(c.Trim().ToUpperInvariant()))) return "Categoría no válida.";
            if (dto.CoachUserId is { } c2 && c2 != Guid.Empty && !(await ActiveMemberIdsAsync(orgId, "coach", ct)).Contains(c2))
                return "Ese entrenador no es miembro activo de la entidad.";
            return null;
        }

        private static void ApplyCategories(Team t, List<string>? categories)
        {
            var set = (categories ?? new()).Select(c => c.Trim().ToUpperInvariant()).ToHashSet();
            t.Bc1 = set.Contains("BC1");
            t.Bc2 = set.Contains("BC2");
            t.Bc3 = set.Contains("BC3");
            t.Bc4 = set.Contains("BC4");
        }

        public async Task<ResponseContract<OrgTeamDto>> CreateTeamAsync(Guid userId, Guid orgId, SaveOrgTeamDto dto, CancellationToken ct = default)
        {
            var org = await AdministeredAsync(userId, orgId, ct);
            if (org == null) return ResponseContract<OrgTeamDto>.Forbidden("No administras esta entidad.");
            if (await ValidateTeamAsync(orgId, dto, ct) is { } error) return ResponseContract<OrgTeamDto>.Invalid(error);
            var team = new Team
            {
                TeamId = Guid.NewGuid(),
                NameTeam = Clean(dto.Name, 100),
                // Sin entrenador, el equipo queda a nombre del administrador hasta que se asigne uno.
                CoachId = dto.CoachUserId is { } c && c != Guid.Empty ? c : userId,
                Status = true,
                OrganizationId = orgId,
                Country = org.Country,
                CreatedAt = DateTime.UtcNow,
            };
            ApplyCategories(team, dto.Categories);
            context.Teams.Add(team);
            await context.SaveChangesAsync(ct);
            if (dto.CoachUserId is { } coach && coach != Guid.Empty)
                await notifier.NotifyAsync(coach, userId, NotificationKinds.Team,
                    $"Estás a cargo de {team.NameTeam}", $"{org.Name} te asignó este equipo.", team.TeamId, ct, $"team:{team.TeamId}");
            return ResponseContract<OrgTeamDto>.Created((await TeamDtoAsync(orgId, team.TeamId, ct))!, "Equipo creado");
        }

        public async Task<ResponseContract<OrgTeamDto>> UpdateTeamAsync(Guid userId, Guid orgId, Guid teamId, SaveOrgTeamDto dto, CancellationToken ct = default)
        {
            var org = await AdministeredAsync(userId, orgId, ct);
            if (org == null) return ResponseContract<OrgTeamDto>.Forbidden("No administras esta entidad.");
            var team = await context.Teams.FirstOrDefaultAsync(t => t.TeamId == teamId && t.OrganizationId == orgId && t.Status != false, ct);
            if (team == null) return ResponseContract<OrgTeamDto>.NotFound("El equipo no existe.");
            if (await ValidateTeamAsync(orgId, dto, ct) is { } error) return ResponseContract<OrgTeamDto>.Invalid(error);
            team.NameTeam = Clean(dto.Name, 100);
            if (dto.Categories != null) ApplyCategories(team, dto.Categories);
            var coaches = await ActiveMemberIdsAsync(orgId, "coach", ct);
            var newCoach = dto.CoachUserId is { } c && c != Guid.Empty ? c : (Guid?)null;
            var oldCoach = coaches.Contains(team.CoachId) ? team.CoachId : (Guid?)null;
            if (newCoach != oldCoach)
            {
                team.CoachId = newCoach ?? userId;
                if (newCoach is { } assigned)
                    await notifier.NotifyAsync(assigned, userId, NotificationKinds.Team,
                        $"Estás a cargo de {team.NameTeam}", $"{org.Name} te asignó este equipo.", team.TeamId, ct, $"team:{team.TeamId}");
            }
            team.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            return ResponseContract<OrgTeamDto>.Ok((await TeamDtoAsync(orgId, teamId, ct))!, "Equipo actualizado");
        }

        public async Task<ResponseContract<OrgTeamDto>> AddTeamAthletesAsync(Guid userId, Guid orgId, Guid teamId, OrgTeamAthletesDto dto, CancellationToken ct = default)
        {
            if (await AdministeredAsync(userId, orgId, ct) == null)
                return ResponseContract<OrgTeamDto>.Forbidden("No administras esta entidad.");
            if (!await context.Teams.AnyAsync(t => t.TeamId == teamId && t.OrganizationId == orgId && t.Status != false, ct))
                return ResponseContract<OrgTeamDto>.NotFound("El equipo no existe.");
            var athletes = await ActiveMemberIdsAsync(orgId, "athlete", ct);
            var ids = (dto.UserIds ?? new()).Distinct().ToList();
            if (ids.Count == 0) return ResponseContract<OrgTeamDto>.Invalid("Elige al menos un atleta.");
            if (ids.Any(id => !athletes.Contains(id)))
                return ResponseContract<OrgTeamDto>.Invalid("Solo puedes agregar atletas activos de la entidad.");
            foreach (var id in ids) await JoinTeamAsync(teamId, id, ct);
            return ResponseContract<OrgTeamDto>.Ok((await TeamDtoAsync(orgId, teamId, ct))!, "Atletas agregados");
        }

        public async Task<ResponseContract<OrgTeamDto>> RemoveTeamAthleteAsync(Guid userId, Guid orgId, Guid teamId, Guid athleteId, CancellationToken ct = default)
        {
            if (await AdministeredAsync(userId, orgId, ct) == null)
                return ResponseContract<OrgTeamDto>.Forbidden("No administras esta entidad.");
            var row = await context.TeamsUsers.FirstOrDefaultAsync(tu =>
                tu.TeamId == teamId && tu.UserId == athleteId && tu.Status && tu.Team!.OrganizationId == orgId, ct);
            if (row == null) return ResponseContract<OrgTeamDto>.NotFound("Ese atleta no está en el equipo.");
            row.Status = false;
            await context.SaveChangesAsync(ct);
            await ActiveMacroTransfer.TryAsync(context, athleteId, ct);
            return ResponseContract<OrgTeamDto>.Ok((await TeamDtoAsync(orgId, teamId, ct))!, "Atleta retirado del equipo");
        }

        // ── Rendimiento ──────────────────────────────────────────────

        private static readonly string[] DoneStatuses = ["finalizada", "terminada", "completada"];

        public async Task<ResponseContract<OrgPerformanceDto>> PerformanceAsync(Guid userId, Guid orgId, Guid? teamId, string? category, int days, CancellationToken ct = default)
        {
            if (await AdministeredAsync(userId, orgId, ct) == null)
                return ResponseContract<OrgPerformanceDto>.Forbidden("No administras esta entidad.");
            var athletes = await ActiveMemberIdsAsync(orgId, "athlete", ct);
            if (teamId is { } tid)
            {
                var inTeam = await context.TeamsUsers.AsNoTracking().Where(tu => tu.TeamId == tid && tu.Status).Select(tu => tu.UserId).ToListAsync(ct);
                athletes = athletes.Where(inTeam.Contains).ToList();
            }
            if (!string.IsNullOrWhiteSpace(category))
            {
                var cat = category.Trim().ToUpperInvariant();
                var match = await context.Users.AsNoTracking().Where(u => athletes.Contains(u.UserId) && u.Category != null && u.Category.ToUpper() == cat)
                    .Select(u => u.UserId).ToListAsync(ct);
                athletes = athletes.Where(match.Contains).ToList();
            }
            return ResponseContract<OrgPerformanceDto>.Ok(await PerformanceCoreAsync(orgId, athletes, Math.Clamp(days, 7, 365), ct));
        }

        private async Task<OrgPerformanceDto> PerformanceCoreAsync(Guid orgId, List<Guid> athletes, int days, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var from = now.AddDays(-days);
            var prevFrom = from.AddDays(-days);
            var users = await context.Users.AsNoTracking().Where(u => athletes.Contains(u.UserId))
                .Select(u => new { u.UserId, u.FirstName, u.LastName, u.Category }).ToListAsync(ct);
            var teamRows = await context.TeamsUsers.AsNoTracking()
                .Where(tu => tu.Status && athletes.Contains(tu.UserId) && tu.Team!.OrganizationId == orgId)
                .Select(tu => new { tu.UserId, Team = tu.Team!.NameTeam, tu.Team.CoachId })
                .ToListAsync(ct);
            var coachIds = await ActiveMemberIdsAsync(orgId, "coach", ct);
            var coachNames = await CoachNamesAsync(teamRows.Select(t => t.CoachId).Where(coachIds.Contains).Distinct().ToList(), ct);

            // Sesiones de los microciclos que ya empezaron y tocan el periodo.
            var sessions = await context.TrainingSessions.AsNoTracking()
                .Where(s => athletes.Contains(s.Microcycle!.Macrocycle!.AthleteId) && s.Status != "cancelada" &&
                            s.Microcycle.StartDate <= now && s.Microcycle.EndDate >= prevFrom)
                .Select(s => new { s.Microcycle!.Macrocycle!.AthleteId, s.Status, s.EndTime, s.Microcycle.StartDate, s.Microcycle.EndDate })
                .ToListAsync(ct);

            var result = new OrgPerformanceDto { Kpis = new OrgKpisDto { Days = days } };
            var inRange = new List<double>();
            var inPrev = new List<double>();
            foreach (var u in users)
            {
                var evals = await AthleteEvaluations.ListAsync(context, u.UserId, null, null, ct);
                var recent = evals.Where(e => e.Date >= from).ToList();
                var previous = evals.Where(e => e.Date >= prevFrom && e.Date < from).ToList();
                inRange.AddRange(recent.Where(e => e.Percent != null).Select(e => e.Percent!.Value));
                inPrev.AddRange(previous.Where(e => e.Percent != null).Select(e => e.Percent!.Value));
                var mine = sessions.Where(s => s.AthleteId == u.UserId).ToList();
                var done = mine.Count(s => DoneStatuses.Contains(s.Status) && (s.EndTime ?? s.StartDate) >= from);
                var planned = mine.Count(s => s.EndDate >= from);
                var donePrev = mine.Count(s => DoneStatuses.Contains(s.Status) && (s.EndTime ?? s.StartDate) >= prevFrom && (s.EndTime ?? s.StartDate) < from);
                var last = evals.FirstOrDefault();
                var teams = teamRows.Where(t => t.UserId == u.UserId).ToList();

                result.Athletes.Add(new OrgPerformanceRowDto
                {
                    UserId = u.UserId,
                    Name = Name(u.FirstName, u.LastName),
                    Category = u.Category,
                    Teams = teams.Select(t => t.Team ?? "—").Distinct().ToList(),
                    Coaches = teams.Where(t => coachNames.ContainsKey(t.CoachId)).Select(t => coachNames[t.CoachId]).Distinct().ToList(),
                    LastEvaluationDate = last?.Date,
                    LastEvaluationKind = last?.Kind,
                    LastEffectiveness = last?.Percent,
                    Trend = evals.Where(e => e.Percent != null).Take(8).Reverse().Select(e => e.Percent!.Value).ToList(),
                    Evaluations = recent.Count,
                    SessionsDone = done,
                    SessionsPlanned = planned,
                });
                result.Kpis.Evaluations += recent.Count;
                result.Kpis.EvaluationsPrevious += previous.Count;
                result.Kpis.SessionsDone += done;
                result.Kpis.SessionsPlanned += planned;
                result.Kpis.SessionsDonePrevious += donePrev;
                if (recent.Count == 0 && done == 0) result.Kpis.InactiveAthletes++;
            }
            result.Kpis.AverageEffectiveness = inRange.Count == 0 ? null : Math.Round(inRange.Average(), 1);
            result.Kpis.AverageEffectivenessPrevious = inPrev.Count == 0 ? null : Math.Round(inPrev.Average(), 1);
            result.Athletes = result.Athletes
                .OrderByDescending(a => a.LastEvaluationDate ?? DateTime.MinValue)
                .ThenBy(a => a.Name)
                .ToList();
            return result;
        }
    }
}
