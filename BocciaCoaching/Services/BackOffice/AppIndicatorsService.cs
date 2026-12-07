using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.Admin;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.BackOffice
{
    public interface IAppIndicatorsService
    {
        Task<ResponseContract<AppIndicatorsDto>> GetSummaryAsync(IndicatorsRangeQuery query, CancellationToken cancellationToken = default);
        Task<ResponseContract<PagedResult<AdminEvaluationItemDto>>> SearchEvaluationsAsync(AdminEvaluationQuery query, CancellationToken cancellationToken = default);
        Task<ResponseContract<PagedResult<AdminTeamActivityDto>>> SearchTeamsAsync(AdminTeamActivityQuery query, CancellationToken cancellationToken = default);

        /// <summary>
        /// Elimina una evaluación (fuerza, dirección o SAREMAS+) con todos sus lanzamientos,
        /// atletas inscritos y estadísticas. Pensado para corregir pruebas registradas por error.
        /// </summary>
        Task<ResponseContract<AdminEvaluationDeletedDto>> DeleteEvaluationAsync(Guid actorId, string kind, Guid evaluationId, string? reason, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// ES: Indicadores de uso de la aplicación para el back office: evaluaciones de fuerza,
    /// dirección y SAREMAS+ (terminadas, pendientes, canceladas), equipos, macrociclos,
    /// sesiones de entrenamiento y bienestar. Los listados se paginan en la base de datos.
    /// </summary>
    public sealed class AppIndicatorsService(ApplicationDbContext context, BackOfficeClock clock, ILogger<AppIndicatorsService> logger) : IAppIndicatorsService
    {
        private static readonly TimeSpan StaleAfter = TimeSpan.FromDays(7);

        /// <summary>Fila común de las tres tablas de evaluaciones.</summary>
        private sealed class EvalRow
        {
            public Guid Id { get; set; }
            public DateTime EvaluationDate { get; set; }
            public string? State { get; set; }
            public string? Description { get; set; }
            public Guid TeamId { get; set; }
            public string? TeamName { get; set; }
            public Guid CoachId { get; set; }
            public string? CoachFirstName { get; set; }
            public string? CoachLastName { get; set; }
            public string? CoachEmail { get; set; }
            public DateTime CreatedAt { get; set; }
            public DateTime? UpdatedAt { get; set; }
        }

        private IQueryable<EvalRow> Rows(string kind) => kind switch
        {
            EvaluationKinds.Strength => context.AssessStrengths.AsNoTracking().Select(a => new EvalRow
            {
                Id = a.AssessStrengthId, EvaluationDate = a.EvaluationDate, State = a.State, Description = a.Description,
                TeamId = a.TeamId, TeamName = a.Team!.NameTeam, CoachId = a.CoachId,
                CoachFirstName = a.Coach!.FirstName, CoachLastName = a.Coach.LastName, CoachEmail = a.Coach.Email,
                CreatedAt = a.CreatedAt, UpdatedAt = a.UpdatedAt
            }),
            EvaluationKinds.Direction => context.AssessDirections.AsNoTracking().Select(a => new EvalRow
            {
                Id = a.AssessDirectionId, EvaluationDate = a.EvaluationDate, State = a.State, Description = a.Description,
                TeamId = a.TeamId, TeamName = a.Team!.NameTeam, CoachId = a.CoachId,
                CoachFirstName = a.Coach!.FirstName, CoachLastName = a.Coach.LastName, CoachEmail = a.Coach.Email,
                CreatedAt = a.CreatedAt, UpdatedAt = a.UpdatedAt
            }),
            EvaluationKinds.Saremas => context.SaremasEvaluations.AsNoTracking().Select(a => new EvalRow
            {
                Id = a.SaremasEvaluationId, EvaluationDate = a.EvaluationDate, State = a.State, Description = a.Description,
                TeamId = a.TeamId, TeamName = a.Team!.NameTeam, CoachId = a.CoachId,
                CoachFirstName = a.Coach!.FirstName, CoachLastName = a.Coach.LastName, CoachEmail = a.Coach.Email,
                CreatedAt = a.CreatedAt, UpdatedAt = a.UpdatedAt
            }),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };

        private static IQueryable<EvalRow> InRange(IQueryable<EvalRow> rows, DateTime? from, DateTime? to)
        {
            if (from is { } f) rows = rows.Where(r => r.EvaluationDate >= f.Date);
            if (to is { } t)
            {
                var end = t.Date.AddDays(1);
                rows = rows.Where(r => r.EvaluationDate < end);
            }
            return rows;
        }

        // ════════════════════════════════════════════════════════════════════
        // RESUMEN
        // ════════════════════════════════════════════════════════════════════

        public async Task<ResponseContract<AppIndicatorsDto>> GetSummaryAsync(IndicatorsRangeQuery query, CancellationToken cancellationToken = default)
        {
            if (query.From is { } f && query.To is { } t && f.Date > t.Date)
                return ResponseContract<AppIndicatorsDto>.Invalid("La fecha inicial no puede ser posterior a la final.");

            var now = clock.UtcNow;
            var today = clock.LocalToday;
            var since30 = now.AddDays(-30);
            var staleLimit = now - StaleAfter;

            var dto = new AppIndicatorsDto { GeneratedAt = now, From = query.From, To = query.To };

            foreach (var kind in EvaluationKinds.All)
            {
                var rows = InRange(Rows(kind), query.From, query.To);

                var byState = await rows
                    .GroupBy(r => r.State)
                    .Select(g => new { State = g.Key, Count = g.Count() })
                    .ToListAsync(cancellationToken);

                int Count(string state) => byState
                    .Where(x => EvaluationStates.Normalize(x.State) == state)
                    .Sum(x => x.Count);

                var completedRaw = EvaluationStates.CompletedRaw;
                var pendingRaw = EvaluationStates.PendingRaw;

                var item = new EvaluationKindIndicatorDto
                {
                    Kind = kind,
                    Label = EvaluationKinds.Label(kind),
                    Total = byState.Sum(x => x.Count),
                    Pending = Count(EvaluationStates.Pending),
                    Completed = Count(EvaluationStates.Completed),
                    Cancelled = Count(EvaluationStates.Cancelled),
                    CompletedLast30Days = await rows.CountAsync(r => completedRaw.Contains(r.State!)
                        && (r.UpdatedAt ?? r.CreatedAt) >= since30, cancellationToken),
                    TeamsEvaluated = await rows.Where(r => completedRaw.Contains(r.State!))
                        .Select(r => r.TeamId).Distinct().CountAsync(cancellationToken),
                    StalePending = await rows.CountAsync(r => pendingRaw.Contains(r.State!)
                        && (r.UpdatedAt ?? r.CreatedAt) < staleLimit, cancellationToken),
                    AthletesEvaluated = await CountAthletesEvaluatedAsync(kind, rows.Where(r => completedRaw.Contains(r.State!)), cancellationToken)
                };
                var notCancelled = item.Total - item.Cancelled;
                item.CompletionRate = notCancelled <= 0 ? 0 : Math.Round(item.Completed * 100.0 / notCancelled, 1);
                dto.Evaluations.Add(item);
            }

            dto.TotalEvaluations = dto.Evaluations.Sum(e => e.Total);
            dto.PendingEvaluations = dto.Evaluations.Sum(e => e.Pending);
            dto.CompletedEvaluations = dto.Evaluations.Sum(e => e.Completed);
            dto.CancelledEvaluations = dto.Evaluations.Sum(e => e.Cancelled);

            // ── Equipos y usuarios ───────────────────────────────────────
            dto.TotalTeams = await context.Teams.CountAsync(cancellationToken);
            dto.ActiveTeams = await context.Teams.CountAsync(t => t.Status != false, cancellationToken);
            var teamIds = await context.AssessStrengths.Select(a => a.TeamId)
                .Union(context.AssessDirections.Select(a => a.TeamId))
                .Union(context.SaremasEvaluations.Select(a => a.TeamId))
                .Distinct().CountAsync(cancellationToken);
            dto.TeamsWithEvaluations = teamIds;
            dto.Coaches = await context.UserRoles.Where(ur => ur.RolId == RoleIds.Coach)
                .Select(ur => ur.UserId).Distinct().CountAsync(cancellationToken);
            dto.Athletes = await context.UserRoles.Where(ur => ur.RolId == RoleIds.Athlete)
                .Select(ur => ur.UserId).Distinct().CountAsync(cancellationToken);

            // ── Macrociclos ──────────────────────────────────────────────
            dto.TotalMacrocycles = await context.Macrocycles.CountAsync(cancellationToken);
            dto.ActiveMacrocycles = await context.Macrocycles.CountAsync(m => m.StartDate <= today && m.EndDate >= today, cancellationToken);
            dto.FinishedMacrocycles = await context.Macrocycles.CountAsync(m => m.EndDate < today, cancellationToken);
            dto.UpcomingMacrocycles = await context.Macrocycles.CountAsync(m => m.StartDate > today, cancellationToken);

            // ── Sesiones de entrenamiento ────────────────────────────────
            var sessions = await context.TrainingSessions
                .GroupBy(s => s.Status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToListAsync(cancellationToken);
            dto.TrainingSessionsByStatus = sessions.ToDictionary(s => string.IsNullOrWhiteSpace(s.Status) ? "sin_estado" : s.Status, s => s.Count);
            dto.TotalTrainingSessions = sessions.Sum(s => s.Count);

            // ── Bienestar ────────────────────────────────────────────────
            var last7 = today.AddDays(-7);
            var last30 = today.AddDays(-30);
            dto.WellnessAssessments = await context.DailyWellnessAssessments.CountAsync(cancellationToken);
            dto.WellnessLast7Days = await context.DailyWellnessAssessments.CountAsync(w => w.AssessmentDate >= last7, cancellationToken);
            dto.AthletesReportingWellness30Days = await context.DailyWellnessAssessments
                .Where(w => w.AssessmentDate >= last30)
                .Select(w => w.AthleteId).Distinct().CountAsync(cancellationToken);

            // ── Evolución mensual (12 meses, por fecha de creación) ──────
            var firstMonth = new DateTime(today.Year, today.Month, 1).AddMonths(-11);
            var created = new List<(string Kind, DateTime Date, string? State)>();
            foreach (var kind in EvaluationKinds.All)
            {
                var list = await Rows(kind)
                    .Where(r => r.CreatedAt >= firstMonth)
                    .Select(r => new { r.CreatedAt, r.State })
                    .ToListAsync(cancellationToken);
                created.AddRange(list.Select(x => (kind, x.CreatedAt, x.State)));
            }
            for (var m = firstMonth; m <= today; m = m.AddMonths(1))
            {
                var inMonth = created.Where(c => c.Date.Year == m.Year && c.Date.Month == m.Month).ToList();
                dto.Monthly.Add(new MonthlyEvaluationsDto
                {
                    Month = m.ToString("yyyy-MM"),
                    Strength = inMonth.Count(c => c.Kind == EvaluationKinds.Strength),
                    Direction = inMonth.Count(c => c.Kind == EvaluationKinds.Direction),
                    Saremas = inMonth.Count(c => c.Kind == EvaluationKinds.Saremas),
                    Completed = inMonth.Count(c => EvaluationStates.Normalize(c.State) == EvaluationStates.Completed)
                });
            }

            return ResponseContract<AppIndicatorsDto>.Ok(dto);
        }

        /// <summary>
        /// Atletas distintos de las evaluaciones dadas. Para fuerza y dirección se usan los
        /// atletas inscritos (AthletesToEvaluated / AthletesToEvaluatedDirection) y, si esa tabla
        /// no existe en la base de datos, los que registraron lanzamientos.
        /// </summary>
        private async Task<int> CountAthletesEvaluatedAsync(string kind, IQueryable<EvalRow> evaluations, CancellationToken ct)
        {
            var ids = evaluations.Select(e => e.Id);
            switch (kind)
            {
                case EvaluationKinds.Strength:
                    return await WithMissingTableFallback<int>(
                        () => context.AthletesToEvaluated.Where(x => ids.Contains(x.AssessStrengthId))
                            .Select(x => x.AthleteId)
                            .Union(context.EvaluationDetailStrengths.Where(x => ids.Contains(x.AssessStrengthId)).Select(x => x.AthleteId))
                            .Distinct().CountAsync(ct),
                        () => context.EvaluationDetailStrengths.Where(x => ids.Contains(x.AssessStrengthId))
                            .Select(x => x.AthleteId).Distinct().CountAsync(ct));
                case EvaluationKinds.Direction:
                    return await WithMissingTableFallback<int>(
                        () => context.AthletesToEvaluatedDirection.Where(x => ids.Contains(x.AssessDirectionId))
                            .Select(x => x.AthleteId)
                            .Union(context.EvaluationDetailDirections.Where(x => ids.Contains(x.AssessDirectionId)).Select(x => x.AthleteId))
                            .Distinct().CountAsync(ct),
                        () => context.EvaluationDetailDirections.Where(x => ids.Contains(x.AssessDirectionId))
                            .Select(x => x.AthleteId).Distinct().CountAsync(ct));
                default:
                    return await context.SaremasAthleteEvaluations.Where(x => ids.Contains(x.SaremasEvalId))
                        .Select(x => x.AthleteId).Distinct().CountAsync(ct);
            }
        }

        /// <summary>
        /// Ejecuta <paramref name="primary"/> y, si MySQL responde que una tabla no existe
        /// (error 1146), registra un aviso y usa <paramref name="fallback"/>. Así el back office
        /// sigue funcionando en bases de datos a las que les falta alguna tabla auxiliar.
        /// </summary>
        private async Task<T> WithMissingTableFallback<T>(Func<Task<T>> primary, Func<Task<T>> fallback)
        {
            try
            {
                return await primary();
            }
            catch (Exception ex) when (IsMissingTable(ex))
            {
                logger.LogWarning("Indicadores: falta una tabla en la base de datos ({Message}). Se usan los lanzamientos registrados.", ex.InnerException?.Message ?? ex.Message);
                return await fallback();
            }
        }

        private static bool IsMissingTable(Exception ex)
        {
            for (var e = ex; e is not null; e = e.InnerException)
                if (e is MySqlConnector.MySqlException { Number: 1146 })
                    return true;
            return false;
        }

        // ════════════════════════════════════════════════════════════════════
        // LISTADO DE EVALUACIONES (paginado)
        // ════════════════════════════════════════════════════════════════════

        public async Task<ResponseContract<PagedResult<AdminEvaluationItemDto>>> SearchEvaluationsAsync(AdminEvaluationQuery query, CancellationToken cancellationToken = default)
        {
            var kind = query.Kind?.Trim().ToLowerInvariant();
            if (!string.IsNullOrEmpty(kind) && !EvaluationKinds.All.Contains(kind))
                return ResponseContract<PagedResult<AdminEvaluationItemDto>>.Invalid("Tipo de evaluación no válido (strength, direction o saremas).");

            var state = query.State?.Trim().ToLowerInvariant();
            var stateRaw = EvaluationStates.RawFor(state);
            if (!string.IsNullOrEmpty(state) && stateRaw is null)
                return ResponseContract<PagedResult<AdminEvaluationItemDto>>.Invalid("Estado no válido (pending, completed o cancelled).");

            string[] kinds = string.IsNullOrEmpty(kind) ? EvaluationKinds.All : [kind!];
            var staleLimit = clock.UtcNow - StaleAfter;

            IQueryable<EvalRow> Filtered(string k)
            {
                var rows = InRange(Rows(k), query.From, query.To);
                if (stateRaw is not null) rows = rows.Where(r => stateRaw.Contains(r.State!));
                if (query.TeamId is { } teamId) rows = rows.Where(r => r.TeamId == teamId);
                if (query.Stale == true)
                {
                    var pending = EvaluationStates.PendingRaw;
                    rows = rows.Where(r => pending.Contains(r.State!) && (r.UpdatedAt ?? r.CreatedAt) < staleLimit);
                }
                if (!string.IsNullOrWhiteSpace(query.Search))
                {
                    var term = query.Search.Trim();
                    rows = rows.Where(r =>
                        (r.Description != null && r.Description.Contains(term)) ||
                        (r.TeamName != null && r.TeamName.Contains(term)) ||
                        (r.CoachFirstName != null && r.CoachFirstName.Contains(term)) ||
                        (r.CoachLastName != null && r.CoachLastName.Contains(term)) ||
                        (r.CoachEmail != null && r.CoachEmail.Contains(term)));
                }
                return rows;
            }

            // Cada tipo se pagina en la base de datos. Con varios tipos se traen solo las
            // claves de las primeras (página x tamaño) filas de cada uno, se mezclan por
            // fecha y luego se cargan los detalles de la página pedida.
            var total = 0;
            var keys = new List<(string Kind, Guid Id, DateTime Date, DateTime CreatedAt)>();
            var take = query.Skip + query.PageSize;
            foreach (var k in kinds)
            {
                var rows = Filtered(k);
                total += await rows.CountAsync(cancellationToken);
                var ordered = rows.OrderByDescending(r => r.EvaluationDate).ThenByDescending(r => r.CreatedAt);
                var slice = kinds.Length == 1
                    ? ordered.Skip(query.Skip).Take(query.PageSize)
                    : ordered.Take(take);
                var list = await slice.Select(r => new { r.Id, r.EvaluationDate, r.CreatedAt }).ToListAsync(cancellationToken);
                keys.AddRange(list.Select(x => (k, x.Id, x.EvaluationDate, x.CreatedAt)));
            }

            var pageKeys = kinds.Length == 1
                ? keys
                : keys.OrderByDescending(x => x.Date).ThenByDescending(x => x.CreatedAt)
                    .Skip(query.Skip).Take(query.PageSize).ToList();

            var items = new List<AdminEvaluationItemDto>();
            foreach (var group in pageKeys.GroupBy(x => x.Kind))
            {
                var ids = group.Select(x => x.Id).ToList();
                var details = await Rows(group.Key).Where(r => ids.Contains(r.Id)).ToListAsync(cancellationToken);
                var athletes = await AthletesPerEvaluationAsync(group.Key, ids, cancellationToken);
                var throws = await ThrowsPerEvaluationAsync(group.Key, ids, cancellationToken);

                foreach (var r in details)
                {
                    var athleteCount = athletes.GetValueOrDefault(r.Id);
                    var throwCount = throws.GetValueOrDefault(r.Id);
                    var expected = athleteCount * EvaluationKinds.ThrowsPerAthlete(group.Key);
                    items.Add(new AdminEvaluationItemDto
                    {
                        EvaluationId = r.Id,
                        Kind = group.Key,
                        KindLabel = EvaluationKinds.Label(group.Key),
                        Description = r.Description,
                        EvaluationDate = r.EvaluationDate,
                        State = EvaluationStates.Normalize(r.State),
                        TeamId = r.TeamId,
                        TeamName = r.TeamName,
                        CoachId = r.CoachId,
                        CoachName = $"{r.CoachFirstName} {r.CoachLastName}".Trim(),
                        CoachEmail = r.CoachEmail,
                        AthletesCount = athleteCount,
                        ThrowsCount = throwCount,
                        ExpectedThrows = expected,
                        Progress = expected <= 0 ? 0 : Math.Min(100, Math.Round(throwCount * 100.0 / expected, 1)),
                        CreatedAt = r.CreatedAt,
                        UpdatedAt = r.UpdatedAt
                    });
                }
            }

            var order = pageKeys.Select((k, i) => (k.Kind, k.Id, i)).ToDictionary(x => (x.Kind, x.Id), x => x.i);
            items = items.OrderBy(i => order.GetValueOrDefault((i.Kind, i.EvaluationId))).ToList();

            return ResponseContract<PagedResult<AdminEvaluationItemDto>>.Ok(new PagedResult<AdminEvaluationItemDto>
            {
                Items = items,
                Page = query.Page,
                PageSize = query.PageSize,
                TotalItems = total
            });
        }

        private async Task<Dictionary<Guid, int>> AthletesPerEvaluationAsync(string kind, List<Guid> ids, CancellationToken ct)
        {
            // Pares (evaluación, atleta): inscritos + los que ya lanzaron. Si la tabla de
            // inscritos no existe, solo los que lanzaron.
            List<(Guid EvalId, Guid AthleteId)> pairs;
            switch (kind)
            {
                case EvaluationKinds.Strength:
                {
                    var thrown = await context.EvaluationDetailStrengths.Where(x => ids.Contains(x.AssessStrengthId))
                        .Select(x => new { x.AssessStrengthId, x.AthleteId }).Distinct().ToListAsync(ct);
                    var registered = await WithMissingTableFallback<List<(Guid, Guid)>>(
                        async () => (await context.AthletesToEvaluated.Where(x => ids.Contains(x.AssessStrengthId))
                            .Select(x => new { x.AssessStrengthId, x.AthleteId }).ToListAsync(ct))
                            .Select(x => (x.AssessStrengthId, x.AthleteId)).ToList(),
                        () => Task.FromResult(new List<(Guid, Guid)>()));
                    pairs = thrown.Select(x => (x.AssessStrengthId, x.AthleteId)).Concat(registered).ToList();
                    break;
                }
                case EvaluationKinds.Direction:
                {
                    var thrown = await context.EvaluationDetailDirections.Where(x => ids.Contains(x.AssessDirectionId))
                        .Select(x => new { x.AssessDirectionId, x.AthleteId }).Distinct().ToListAsync(ct);
                    var registered = await WithMissingTableFallback<List<(Guid, Guid)>>(
                        async () => (await context.AthletesToEvaluatedDirection.Where(x => ids.Contains(x.AssessDirectionId))
                            .Select(x => new { x.AssessDirectionId, x.AthleteId }).ToListAsync(ct))
                            .Select(x => (x.AssessDirectionId, x.AthleteId)).ToList(),
                        () => Task.FromResult(new List<(Guid, Guid)>()));
                    pairs = thrown.Select(x => (x.AssessDirectionId, x.AthleteId)).Concat(registered).ToList();
                    break;
                }
                default:
                    pairs = (await context.SaremasAthleteEvaluations.Where(x => ids.Contains(x.SaremasEvalId))
                            .Select(x => new { x.SaremasEvalId, x.AthleteId }).ToListAsync(ct))
                        .Select(x => (x.SaremasEvalId, x.AthleteId)).ToList();
                    break;
            }

            return pairs.GroupBy(p => p.EvalId).ToDictionary(g => g.Key, g => g.Select(p => p.AthleteId).Distinct().Count());
        }

        private async Task<Dictionary<Guid, int>> ThrowsPerEvaluationAsync(string kind, List<Guid> ids, CancellationToken ct)
        {
            var list = kind switch
            {
                EvaluationKinds.Strength => await context.EvaluationDetailStrengths.Where(x => ids.Contains(x.AssessStrengthId))
                    .GroupBy(x => x.AssessStrengthId).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct),
                EvaluationKinds.Direction => await context.EvaluationDetailDirections.Where(x => ids.Contains(x.AssessDirectionId))
                    .GroupBy(x => x.AssessDirectionId).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct),
                _ => await context.SaremasThrows.Where(x => ids.Contains(x.SaremasEvalId))
                    .GroupBy(x => x.SaremasEvalId).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct)
            };
            return list.ToDictionary(x => x.Key, x => x.Count);
        }

        // ════════════════════════════════════════════════════════════════════
        // ELIMINAR EVALUACIÓN
        // ════════════════════════════════════════════════════════════════════

        public async Task<ResponseContract<AdminEvaluationDeletedDto>> DeleteEvaluationAsync(Guid actorId, string kind, Guid evaluationId, string? reason, CancellationToken cancellationToken = default)
        {
            kind = kind?.Trim().ToLowerInvariant() ?? string.Empty;
            if (!EvaluationKinds.All.Contains(kind))
                return ResponseContract<AdminEvaluationDeletedDto>.Invalid("Tipo de evaluación no válido (strength, direction o saremas).");

            reason = reason?.Trim();
            if (string.IsNullOrEmpty(reason) || reason.Length < 5)
                return ResponseContract<AdminEvaluationDeletedDto>.Invalid("Indica el motivo de la eliminación (mínimo 5 caracteres).");
            if (reason.Length > 500)
                return ResponseContract<AdminEvaluationDeletedDto>.Invalid("El motivo no puede superar 500 caracteres.");

            var row = await Rows(kind).FirstOrDefaultAsync(r => r.Id == evaluationId, cancellationToken);
            if (row is null)
                return ResponseContract<AdminEvaluationDeletedDto>.NotFound("La evaluación no existe o ya fue eliminada.");

            var result = new AdminEvaluationDeletedDto
            {
                EvaluationId = evaluationId,
                Kind = kind,
                KindLabel = EvaluationKinds.Label(kind),
                Description = row.Description,
                TeamName = row.TeamName
            };

            // Se borran primero los registros que dependen de la evaluación (no se depende
            // de que la base de datos tenga configurado el borrado en cascada).
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            var id = evaluationId;
            switch (kind)
            {
                case EvaluationKinds.Strength:
                    result.ThrowsDeleted = await context.EvaluationDetailStrengths
                        .Where(x => x.AssessStrengthId == id).ExecuteDeleteAsync(cancellationToken);
                    result.StatisticsDeleted = await context.StrengthStatistics
                        .Where(x => x.AssessStrengthId == id).ExecuteDeleteAsync(cancellationToken);
                    result.AthletesDeleted = await WithMissingTableFallback<int>(
                        () => context.AthletesToEvaluated.Where(x => x.AssessStrengthId == id).ExecuteDeleteAsync(cancellationToken),
                        () => Task.FromResult(0));
                    await context.AssessStrengths.Where(x => x.AssessStrengthId == id).ExecuteDeleteAsync(cancellationToken);
                    break;

                case EvaluationKinds.Direction:
                    result.ThrowsDeleted = await context.EvaluationDetailDirections
                        .Where(x => x.AssessDirectionId == id).ExecuteDeleteAsync(cancellationToken);
                    result.StatisticsDeleted = await context.DirectionStatistics
                        .Where(x => x.AssessDirectionId == id).ExecuteDeleteAsync(cancellationToken);
                    result.AthletesDeleted = await WithMissingTableFallback<int>(
                        () => context.AthletesToEvaluatedDirection.Where(x => x.AssessDirectionId == id).ExecuteDeleteAsync(cancellationToken),
                        () => Task.FromResult(0));
                    await context.AssessDirections.Where(x => x.AssessDirectionId == id).ExecuteDeleteAsync(cancellationToken);
                    break;

                default:
                    result.ThrowsDeleted = await context.SaremasThrows
                        .Where(x => x.SaremasEvalId == id).ExecuteDeleteAsync(cancellationToken);
                    result.AthletesDeleted = await context.SaremasAthleteEvaluations
                        .Where(x => x.SaremasEvalId == id).ExecuteDeleteAsync(cancellationToken);
                    await context.SaremasEvaluations.Where(x => x.SaremasEvaluationId == id).ExecuteDeleteAsync(cancellationToken);
                    break;
            }
            await transaction.CommitAsync(cancellationToken);

            logger.LogWarning(
                "Back office: evaluación eliminada. Tipo={Kind} Id={EvaluationId} Descripción={Description} Equipo={Team} " +
                "Entrenador={Coach} Estado={State} Fecha={Date:yyyy-MM-dd} Lanzamientos={Throws} Atletas={Athletes} " +
                "Estadísticas={Stats} Actor={ActorId} Motivo={Reason}",
                kind, evaluationId, row.Description, row.TeamName, row.CoachEmail, row.State, row.EvaluationDate,
                result.ThrowsDeleted, result.AthletesDeleted, result.StatisticsDeleted, actorId, reason);

            return ResponseContract<AdminEvaluationDeletedDto>.Ok(result, $"Se eliminó la evaluación de {result.KindLabel.ToLowerInvariant()}.");
        }

        // ════════════════════════════════════════════════════════════════════
        // EQUIPOS (paginado)
        // ════════════════════════════════════════════════════════════════════

        public async Task<ResponseContract<PagedResult<AdminTeamActivityDto>>> SearchTeamsAsync(AdminTeamActivityQuery query, CancellationToken cancellationToken = default)
        {
            var pending = EvaluationStates.PendingRaw;
            var completed = EvaluationStates.CompletedRaw;

            var teams = context.Teams.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var term = query.Search.Trim();
                teams = teams.Where(t =>
                    (t.NameTeam != null && t.NameTeam.Contains(term)) ||
                    (t.Country != null && t.Country.Contains(term)) ||
                    (t.Coach != null && ((t.Coach.FirstName != null && t.Coach.FirstName.Contains(term)) ||
                                         (t.Coach.LastName != null && t.Coach.LastName.Contains(term)) ||
                                         (t.Coach.Email != null && t.Coach.Email.Contains(term)))));
            }
            if (!string.IsNullOrWhiteSpace(query.CountryCode))
            {
                var cc = query.CountryCode.Trim().ToUpperInvariant();
                teams = teams.Where(t => t.CountryCode == cc);
            }
            if (!string.IsNullOrWhiteSpace(query.SubdivisionCode))
            {
                var sc = query.SubdivisionCode.Trim().ToUpperInvariant();
                teams = teams.Where(t => t.SubdivisionCode == sc);
            }

            var projected = teams.Select(t => new AdminTeamActivityDto
            {
                TeamId = t.TeamId,
                TeamName = t.NameTeam,
                Country = t.Country,
                Region = t.Region,
                CountryCode = t.CountryCode,
                SubdivisionCode = t.SubdivisionCode,
                Active = t.Status != false,
                CoachName = t.Coach != null ? (t.Coach.FirstName + " " + t.Coach.LastName) : null,
                CoachEmail = t.Coach != null ? t.Coach.Email : null,
                Athletes = context.TeamsUsers.Count(tu => tu.TeamId == t.TeamId && tu.Status
                    && context.UserRoles.Any(ur => ur.UserId == tu.UserId && ur.RolId == RoleIds.Athlete)),
                StrengthCompleted = context.AssessStrengths.Count(a => a.TeamId == t.TeamId && completed.Contains(a.State!)),
                StrengthPending = context.AssessStrengths.Count(a => a.TeamId == t.TeamId && pending.Contains(a.State!)),
                DirectionCompleted = context.AssessDirections.Count(a => a.TeamId == t.TeamId && completed.Contains(a.State!)),
                DirectionPending = context.AssessDirections.Count(a => a.TeamId == t.TeamId && pending.Contains(a.State!)),
                SaremasCompleted = context.SaremasEvaluations.Count(a => a.TeamId == t.TeamId && completed.Contains(a.State!)),
                SaremasPending = context.SaremasEvaluations.Count(a => a.TeamId == t.TeamId && pending.Contains(a.State!)),
                TotalEvaluations = context.AssessStrengths.Count(a => a.TeamId == t.TeamId)
                                   + context.AssessDirections.Count(a => a.TeamId == t.TeamId)
                                   + context.SaremasEvaluations.Count(a => a.TeamId == t.TeamId),
                CreatedAt = t.CreatedAt
            });

            if (query.WithPending == true)
                projected = projected.Where(t => t.StrengthPending + t.DirectionPending + t.SaremasPending > 0);

            var total = await projected.CountAsync(cancellationToken);

            projected = (query.Sort ?? "evaluations").ToLowerInvariant() switch
            {
                "pending" => projected.OrderByDescending(t => t.StrengthPending + t.DirectionPending + t.SaremasPending).ThenBy(t => t.TeamName),
                "athletes" => projected.OrderByDescending(t => t.Athletes).ThenBy(t => t.TeamName),
                "name" => projected.OrderBy(t => t.TeamName),
                "recent" => projected.OrderByDescending(t => t.CreatedAt),
                _ => projected.OrderByDescending(t => t.TotalEvaluations).ThenBy(t => t.TeamName)
            };

            var items = await projected.Skip(query.Skip).Take(query.PageSize).ToListAsync(cancellationToken);

            // Última evaluación de cada equipo de la página (cualquier tipo).
            var pageIds = items.Select(i => i.TeamId).ToList();
            var lastDates = new List<(Guid TeamId, DateTime Last)>();
            lastDates.AddRange((await context.AssessStrengths.Where(a => pageIds.Contains(a.TeamId))
                .GroupBy(a => a.TeamId).Select(g => new { g.Key, Last = g.Max(x => x.EvaluationDate) })
                .ToListAsync(cancellationToken)).Select(x => (x.Key, x.Last)));
            lastDates.AddRange((await context.AssessDirections.Where(a => pageIds.Contains(a.TeamId))
                .GroupBy(a => a.TeamId).Select(g => new { g.Key, Last = g.Max(x => x.EvaluationDate) })
                .ToListAsync(cancellationToken)).Select(x => (x.Key, x.Last)));
            lastDates.AddRange((await context.SaremasEvaluations.Where(a => pageIds.Contains(a.TeamId))
                .GroupBy(a => a.TeamId).Select(g => new { g.Key, Last = g.Max(x => x.EvaluationDate) })
                .ToListAsync(cancellationToken)).Select(x => (x.Key, x.Last)));
            foreach (var item in items)
            {
                var dates = lastDates.Where(d => d.TeamId == item.TeamId).Select(d => d.Last).ToList();
                item.LastEvaluationAt = dates.Count == 0 ? null : dates.Max();
            }

            return ResponseContract<PagedResult<AdminTeamActivityDto>>.Ok(new PagedResult<AdminTeamActivityDto>
            {
                Items = items,
                Page = query.Page,
                PageSize = query.PageSize,
                TotalItems = total
            });
        }
    }
}
