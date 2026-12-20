using System.Text.Json;
using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Macrocycle;
using BocciaCoaching.Models.DTO.Planning;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;
using static BocciaCoaching.Services.Planning.MicroTemplateCatalog;

namespace BocciaCoaching.Services.Planning
{
    public interface IMicroPlanService
    {
        Task<ResponseContract<List<MicroTemplateDto>>> GetTemplatesAsync(Guid coachId, CancellationToken ct = default);
        Task<ResponseContract<MicroTemplateDto>> SaveTemplateAsync(Guid coachId, string typeKey, MicroTemplateDto dto, CancellationToken ct = default);
        Task<ResponseContract<MicroTemplateDto>> ResetTemplateAsync(Guid coachId, string typeKey, CancellationToken ct = default);

        Task<ResponseContract<AthleteVpmDto>> GetVpmAsync(Guid userId, bool isAdmin, Guid athleteId, CancellationToken ct = default);
        Task<ResponseContract<List<AthleteVpmDto>>> GetTeamVpmAsync(Guid userId, bool isAdmin, Guid teamId, CancellationToken ct = default);
        Task<ResponseContract<AthleteVpmDto>> SetVpmAsync(Guid userId, bool isAdmin, Guid athleteId, SetAthleteVpmDto dto, CancellationToken ct = default);

        Task<ResponseContract<AthleteThrowTimeDto>> GetThrowTimeAsync(Guid userId, bool isAdmin, Guid athleteId, CancellationToken ct = default);
        Task<ResponseContract<AthleteThrowTimeDto>> SaveThrowTimeTestAsync(Guid userId, bool isAdmin, Guid athleteId, SaveThrowTimeTestDto dto, CancellationToken ct = default);
        Task<ResponseContract<AthleteThrowTimeDto>> SaveSessionReferenceAsync(Guid userId, bool isAdmin, Guid athleteId, SessionReferenceDto dto, CancellationToken ct = default);

        Task<ResponseContract<MicroPlanDto>> PreviewAsync(Guid userId, bool isAdmin, Guid microcycleId, int? vpm, string? type, CancellationToken ct = default, string? day = null, Guid? sessionId = null);
        Task<ResponseContract<MicroDayMarkResultDto>> SetDayMarkAsync(Guid userId, bool isAdmin, Guid microcycleId, string day, MicroDayMarkDto? dto, CancellationToken ct = default);
        Task<ResponseContract<MicroPlanSaveResultDto>> SaveAsync(Guid userId, bool isAdmin, Guid microcycleId, MicroPlanSaveDto dto, CancellationToken ct = default);
        Task<ResponseContract<PlanningAlertsDto>> AlertsAsync(Guid userId, bool isAdmin, Guid athleteId, DateTime? date, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Genera el microciclo (sesiones de lunes a sábado) a partir de la plantilla del tipo de
    /// semana, el VPM del atleta y el momento del macrociclo (etapa, mesociclo, semana dentro del
    /// mesociclo, competencias y descansos de esa semana).
    /// </summary>
    public sealed class MicroPlanService(
        ApplicationDbContext context,
        ITechnicalCatalogService catalog,
        Notifications.INotifier notifier,
        IPlanningAlertsService alerts,
        IDoubleLoadService doubleLoad,
        ILogger<MicroPlanService> logger) : IMicroPlanService
    {
        private const int MaxVpm = 5000;
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

        // ══════════════════════════════════════════════════════════════
        // PLANTILLAS
        // ══════════════════════════════════════════════════════════════

        public async Task<ResponseContract<List<MicroTemplateDto>>> GetTemplatesAsync(Guid coachId, CancellationToken ct = default)
        {
            var custom = await CustomTemplatesAsync(coachId, ct);
            var names = await catalog.GetNamesAsync(ct);
            var list = TypeKeys.Select(k => names.Apply(custom.TryGetValue(k, out var c) ? c : Default(k))).ToList();
            return ResponseContract<List<MicroTemplateDto>>.Ok(list, "Plantillas de microciclo");
        }

        public async Task<ResponseContract<MicroTemplateDto>> SaveTemplateAsync(Guid coachId, string typeKey, MicroTemplateDto dto, CancellationToken ct = default)
        {
            var key = Normalize(typeKey);
            if (!TypeKeys.Contains(key))
                return ResponseContract<MicroTemplateDto>.Invalid("Tipo de microciclo no válido.");

            var error = Validate(dto);
            if (error is not null)
                return ResponseContract<MicroTemplateDto>.Invalid(error);

            var clean = Clean(key, dto);
            var row = await context.CoachMicroTemplates.FirstOrDefaultAsync(t => t.CoachId == coachId && t.TypeKey == key, ct);
            if (row is null)
            {
                row = new CoachMicroTemplate { CoachId = coachId, TypeKey = key };
                context.CoachMicroTemplates.Add(row);
            }
            row.Json = JsonSerializer.Serialize(clean, JsonOptions);
            row.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);

            clean.IsCustom = true;
            return ResponseContract<MicroTemplateDto>.Ok(clean, "Plantilla guardada");
        }

        public async Task<ResponseContract<MicroTemplateDto>> ResetTemplateAsync(Guid coachId, string typeKey, CancellationToken ct = default)
        {
            var key = Normalize(typeKey);
            var row = await context.CoachMicroTemplates.FirstOrDefaultAsync(t => t.CoachId == coachId && t.TypeKey == key, ct);
            if (row is not null)
            {
                context.CoachMicroTemplates.Remove(row);
                await context.SaveChangesAsync(ct);
            }
            return ResponseContract<MicroTemplateDto>.Ok(Default(key), "Se restauró la plantilla por defecto");
        }

        private async Task<Dictionary<string, MicroTemplateDto>> CustomTemplatesAsync(Guid coachId, CancellationToken ct)
        {
            var rows = await context.CoachMicroTemplates.AsNoTracking()
                .Where(t => t.CoachId == coachId)
                .Select(t => new { t.TypeKey, t.Json })
                .ToListAsync(ct);
            var map = new Dictionary<string, MicroTemplateDto>();
            foreach (var r in rows)
            {
                try
                {
                    var t = JsonSerializer.Deserialize<MicroTemplateDto>(r.Json, JsonOptions);
                    if (t is null || Validate(t) is not null) continue;
                    t.TypeKey = r.TypeKey;
                    t.IsCustom = true;
                    map[r.TypeKey] = t;
                }
                catch (JsonException e)
                {
                    logger.LogWarning(e, "Plantilla de microciclo inválida ({Coach}, {Type})", coachId, r.TypeKey);
                }
            }
            return map;
        }

        private static string? Validate(MicroTemplateDto dto)
        {
            if (dto.Days is null || dto.Days.Count == 0) return "La plantilla debe tener los días de la semana.";
            foreach (var d in dto.Days)
            {
                if (!Days.Contains(Normalize(d.Day))) return $"Día no válido: {d.Day}.";
                if (d.Percent < 0 || d.Percent > 1.2) return "El % de cada día debe estar entre 0 y 120.";
                if (d.Components?.Any(c => c.Percent < 0) == true) return "Los % de los componentes no pueden ser negativos.";
            }
            if (dto.Components?.Any(c => c.Sections?.Any(s => s.Weight < 0) == true) == true)
                return "Los pesos de los ejercicios no pueden ser negativos.";
            return null;
        }

        /// <summary>ES: Completa días y componentes faltantes y normaliza los % de componentes a 1.0.</summary>
        private static MicroTemplateDto Clean(string key, MicroTemplateDto dto)
        {
            var baseline = Default(key);
            var days = Days.Select(dayKey =>
            {
                var d = dto.Days.FirstOrDefault(x => Normalize(x.Day) == dayKey)
                        ?? baseline.Days.First(x => x.Day == dayKey);
                var shares = ComponentKeys.Select(k => Math.Max(0, d.Components?.FirstOrDefault(c => c.Key == k)?.Percent ?? 0)).ToArray();
                var sum = shares.Sum();
                return new MicroTemplateDayDto
                {
                    Day = dayKey,
                    Percent = Math.Round(Math.Clamp(d.Percent, 0, 1.2), 3),
                    OwnDiagonal = d.OwnDiagonal,
                    Components = ComponentKeys.Select((k, i) => new MicroShareDto
                    {
                        Key = k,
                        Percent = sum > 0 ? Math.Round(shares[i] / sum, 4) : 0.25,
                    }).ToList(),
                };
            }).ToList();

            var components = ComponentKeys.Select(k =>
            {
                var c = dto.Components?.FirstOrDefault(x => x.Key == k) ?? baseline.Components.First(x => x.Key == k);
                return new MicroTemplateComponentDto
                {
                    Key = k,
                    Name = ComponentNames[k],
                    Sections = (c.Sections?.Count > 0 ? c.Sections : baseline.Components.First(x => x.Key == k).Sections)
                        .Where(s => !string.IsNullOrWhiteSpace(s.Name))
                        .Select(s => new MicroSectionWeightDto
                        {
                            Code = (s.Code ?? "").Trim(),
                            Name = s.Name.Trim(),
                            Weight = Math.Max(0, s.Weight),
                        }).ToList(),
                };
            }).ToList();

            return new MicroTemplateDto
            {
                TypeKey = key,
                Name = string.IsNullOrWhiteSpace(dto.Name) ? baseline.Name : dto.Name.Trim(),
                Description = dto.Description ?? baseline.Description,
                Days = days,
                Components = components,
            };
        }

        // ══════════════════════════════════════════════════════════════
        // VPM
        // ══════════════════════════════════════════════════════════════

        public async Task<ResponseContract<AthleteVpmDto>> GetVpmAsync(Guid userId, bool isAdmin, Guid athleteId, CancellationToken ct = default)
        {
            if (userId != athleteId && !isAdmin && !await CanManageAthleteAsync(userId, athleteId, ct))
                return ResponseContract<AthleteVpmDto>.Forbidden("No tienes acceso a este atleta.");
            var list = await VpmForAsync(new[] { athleteId }, ct);
            return list.Count == 0
                ? ResponseContract<AthleteVpmDto>.NotFound("El atleta no existe.")
                : ResponseContract<AthleteVpmDto>.Ok(list[0]);
        }

        public async Task<ResponseContract<List<AthleteVpmDto>>> GetTeamVpmAsync(Guid userId, bool isAdmin, Guid teamId, CancellationToken ct = default)
        {
            if (!isAdmin && !await IsCoachOfTeamAsync(userId, teamId, ct))
                return ResponseContract<List<AthleteVpmDto>>.Forbidden("Solo el entrenador del equipo puede ver el VPM de sus atletas.");

            var ids = await context.TeamsUsers.AsNoTracking()
                .Where(tu => tu.TeamId == teamId && tu.Status && tu.User!.UserRoles!.Any(ur => ur.RolId == RoleIds.Athlete))
                .Select(tu => tu.UserId)
                .Distinct()
                .ToListAsync(ct);
            var list = await VpmForAsync(ids, ct);
            return ResponseContract<List<AthleteVpmDto>>.Ok(list.OrderBy(a => a.AthleteName).ToList());
        }

        public async Task<ResponseContract<AthleteVpmDto>> SetVpmAsync(Guid userId, bool isAdmin, Guid athleteId, SetAthleteVpmDto dto, CancellationToken ct = default)
        {
            if (dto.BaseVpm < 50 || dto.BaseVpm > MaxVpm)
                return ResponseContract<AthleteVpmDto>.Invalid($"El VPM debe estar entre 50 y {MaxVpm} lanzamientos.");
            if (!isAdmin && !await CanManageAthleteAsync(userId, athleteId, ct))
                return ResponseContract<AthleteVpmDto>.Forbidden("Solo el entrenador del atleta puede cambiar su VPM.");

            var row = await context.AthleteVpms.FirstOrDefaultAsync(v => v.AthleteId == athleteId, ct);
            if (row is null)
            {
                row = new AthleteVpm { AthleteId = athleteId };
                context.AthleteVpms.Add(row);
            }
            row.BaseVpm = dto.BaseVpm;
            row.VpmSource = "manual";
            row.UpdatedById = userId;
            row.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);

            var list = await VpmForAsync(new[] { athleteId }, ct);
            return ResponseContract<AthleteVpmDto>.Ok(list.FirstOrDefault() ?? new AthleteVpmDto { AthleteId = athleteId, BaseVpm = dto.BaseVpm },
                "VPM actualizado");
        }

        private async Task<List<AthleteVpmDto>> VpmForAsync(IReadOnlyCollection<Guid> athleteIds, CancellationToken ct)
        {
            var users = await context.Users.AsNoTracking()
                .Where(u => athleteIds.Contains(u.UserId))
                .Select(u => new { u.UserId, Name = ((u.FirstName ?? "") + " " + (u.LastName ?? "")).Trim(), u.Category })
                .ToListAsync(ct);
            var saved = await context.AthleteVpms.AsNoTracking()
                .Where(v => athleteIds.Contains(v.AthleteId))
                .ToDictionaryAsync(v => v.AthleteId, ct);

            return users.Select(u =>
            {
                saved.TryGetValue(u.UserId, out var v);
                var hasBase = v is { BaseVpm: > 0 };
                return new AthleteVpmDto
                {
                    AthleteId = u.UserId,
                    AthleteName = u.Name,
                    Category = u.Category,
                    BaseVpm = hasBase ? v!.BaseVpm : SuggestedVpm(u.Category),
                    IsSuggested = !hasBase,
                    Source = !hasBase
                        ? $"Sugerido por categoría {(string.IsNullOrWhiteSpace(u.Category) ? "(sin categoría)" : u.Category!.ToUpperInvariant())}"
                        : v!.VpmSource == "tiempo" && v.SecondsPerBall is > 0
                            ? $"Prueba de tiempo ({v.SecondsPerBall:0.#} s por bola)"
                            : "Definido por el entrenador",
                    UpdatedAt = v?.UpdatedAt,
                    SecondsPerBall = v?.SecondsPerBall,
                    SessionMinutes = v?.SessionMinutes,
                    PhysicalMinutes = v?.PhysicalMinutes,
                    TheoryMinutes = v?.TheoryMinutes,
                    PsychologyMinutes = v?.PsychologyMinutes,
                    NonThrowMinutes = (v?.PhysicalMinutes ?? 0) + (v?.TheoryMinutes ?? 0) + (v?.PsychologyMinutes ?? 0),
                };
            }).ToList();
        }

        // ══════════════════════════════════════════════════════════════
        // PRUEBA DE TIEMPO (10 BOLAS) → VPM
        // ══════════════════════════════════════════════════════════════

        private const int DefaultSessionMinutes = 120;

        /// <summary>ES: Minutos de una sesión con [throws] lanzamientos.</summary>
        public static int SessionDuration(int throws, double secondsPerBall, int nonThrowMinutes) =>
            (int)Math.Round(throws * secondsPerBall / 60.0 + nonThrowMinutes);

        /// <summary>ES: VPM = minutos de lanzamiento × 60 ÷ segundos por bola.</summary>
        public static int? VpmFromTime(double? secondsPerBall, int throwMinutes) =>
            secondsPerBall is > 0 && throwMinutes > 0 ? (int)Math.Floor(throwMinutes * 60.0 / secondsPerBall.Value) : null;

        public async Task<ResponseContract<AthleteThrowTimeDto>> GetThrowTimeAsync(
            Guid userId, bool isAdmin, Guid athleteId, CancellationToken ct = default)
        {
            if (userId != athleteId && !isAdmin && !await CanManageAthleteAsync(userId, athleteId, ct))
                return ResponseContract<AthleteThrowTimeDto>.Forbidden("No tienes acceso a este atleta.");
            var dto = await ThrowTimeForAsync(athleteId, ct);
            return dto is null
                ? ResponseContract<AthleteThrowTimeDto>.NotFound("El atleta no existe.")
                : ResponseContract<AthleteThrowTimeDto>.Ok(dto);
        }

        public async Task<ResponseContract<AthleteThrowTimeDto>> SaveThrowTimeTestAsync(
            Guid userId, bool isAdmin, Guid athleteId, SaveThrowTimeTestDto dto, CancellationToken ct = default)
        {
            if (!isAdmin && !await CanManageAthleteAsync(userId, athleteId, ct))
                return ResponseContract<AthleteThrowTimeDto>.Forbidden("Solo el entrenador del atleta puede registrar la prueba.");

            var throws = (dto.Throws ?? new()).Where(t => t.Setup + t.Gesture + t.Collect > 0).ToList();
            if (throws.Count < 3 || throws.Count > 20)
                return ResponseContract<AthleteThrowTimeDto>.Invalid("Registra entre 3 y 20 lanzamientos (la prueba estándar es de 10).");
            if (throws.Any(t => t.Setup < 0 || t.Gesture < 0 || t.Collect < 0 || t.Setup + t.Gesture + t.Collect > 300))
                return ResponseContract<AthleteThrowTimeDto>.Invalid("Hay tiempos no válidos (negativos o de más de 5 minutos).");

            var test = new AthleteThrowTimeTest
            {
                AthleteId = athleteId,
                CoachId = userId,
                TestDate = DateTime.UtcNow,
                ThrowsJson = JsonSerializer.Serialize(throws.Select(t => new { t.Setup, t.Gesture, t.Collect }), JsonOptions),
                SetupAverage = Math.Round(throws.Average(t => t.Setup), 2),
                GestureAverage = Math.Round(throws.Average(t => t.Gesture), 2),
                CollectAverage = Math.Round(throws.Average(t => t.Collect), 2),
                Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim(),
            };
            test.SecondsPerBall = Math.Round(test.SetupAverage + test.GestureAverage + test.CollectAverage, 2);
            context.AthleteThrowTimeTests.Add(test);

            var row = await VpmRowAsync(athleteId, ct);
            row.SecondsPerBall = test.SecondsPerBall;
            row.UpdatedById = userId;
            row.UpdatedAt = DateTime.UtcNow;
            if (dto.ApplyToVpm) ApplyTimeVpm(row);
            await context.SaveChangesAsync(ct);

            var result = await ThrowTimeForAsync(athleteId, ct);
            return ResponseContract<AthleteThrowTimeDto>.Ok(result!,
                $"Prueba guardada: {test.SecondsPerBall:0.##} s por bola" + (result?.CalculatedVpm is { } v && dto.ApplyToVpm ? $" · VPM {v}" : ""));
        }

        public async Task<ResponseContract<AthleteThrowTimeDto>> SaveSessionReferenceAsync(
            Guid userId, bool isAdmin, Guid athleteId, SessionReferenceDto dto, CancellationToken ct = default)
        {
            if (!isAdmin && !await CanManageAthleteAsync(userId, athleteId, ct))
                return ResponseContract<AthleteThrowTimeDto>.Forbidden("Solo el entrenador del atleta puede cambiar su sesión de referencia.");
            if (dto.SessionMinutes < 15 || dto.SessionMinutes > 480)
                return ResponseContract<AthleteThrowTimeDto>.Invalid("La sesión debe durar entre 15 y 480 minutos.");
            if (dto.PhysicalMinutes < 0 || dto.TheoryMinutes < 0 || dto.PsychologyMinutes < 0)
                return ResponseContract<AthleteThrowTimeDto>.Invalid("Los minutos no pueden ser negativos.");
            if (dto.PhysicalMinutes + dto.TheoryMinutes + dto.PsychologyMinutes >= dto.SessionMinutes)
                return ResponseContract<AthleteThrowTimeDto>.Invalid("Física general, teórica y psicológica deben dejar tiempo para lanzar.");

            var row = await VpmRowAsync(athleteId, ct);
            row.SessionMinutes = dto.SessionMinutes;
            row.PhysicalMinutes = dto.PhysicalMinutes;
            row.TheoryMinutes = dto.TheoryMinutes;
            row.PsychologyMinutes = dto.PsychologyMinutes;
            row.UpdatedById = userId;
            row.UpdatedAt = DateTime.UtcNow;
            if (dto.ApplyToVpm) ApplyTimeVpm(row);
            await context.SaveChangesAsync(ct);

            var result = await ThrowTimeForAsync(athleteId, ct);
            return ResponseContract<AthleteThrowTimeDto>.Ok(result!, "Sesión de referencia guardada");
        }

        private async Task<AthleteVpm> VpmRowAsync(Guid athleteId, CancellationToken ct)
        {
            var row = await context.AthleteVpms.FirstOrDefaultAsync(v => v.AthleteId == athleteId, ct);
            if (row is not null) return row;
            row = new AthleteVpm { AthleteId = athleteId, BaseVpm = 0 };
            context.AthleteVpms.Add(row);
            return row;
        }

        /// <summary>ES: Pone como VPM base el calculado con el tiempo por bola (si hay prueba).</summary>
        private static void ApplyTimeVpm(AthleteVpm row)
        {
            var session = row.SessionMinutes ?? DefaultSessionMinutes;
            var throwMinutes = session - (row.PhysicalMinutes ?? 0) - (row.TheoryMinutes ?? 0) - (row.PsychologyMinutes ?? 0);
            if (VpmFromTime(row.SecondsPerBall, throwMinutes) is { } vpm)
            {
                row.BaseVpm = Math.Clamp(vpm, 50, MaxVpm);
                row.VpmSource = "tiempo";
            }
        }

        private async Task<AthleteThrowTimeDto?> ThrowTimeForAsync(Guid athleteId, CancellationToken ct)
        {
            var vpm = (await VpmForAsync(new[] { athleteId }, ct)).FirstOrDefault();
            if (vpm is null) return null;

            var tests = await context.AthleteThrowTimeTests.AsNoTracking()
                .Where(t => t.AthleteId == athleteId)
                .OrderByDescending(t => t.TestDate)
                .Take(12)
                .ToListAsync(ct);

            ThrowTimeTestDto Map(AthleteThrowTimeTest t)
            {
                List<ThrowTimeDto> throws;
                try { throws = JsonSerializer.Deserialize<List<ThrowTimeDto>>(t.ThrowsJson, JsonOptions) ?? new(); }
                catch (JsonException) { throws = new(); }
                return new ThrowTimeTestDto
                {
                    TestId = t.AthleteThrowTimeTestId,
                    TestDate = t.TestDate,
                    Throws = throws,
                    SetupAverage = t.SetupAverage,
                    GestureAverage = t.GestureAverage,
                    CollectAverage = t.CollectAverage,
                    SecondsPerBall = t.SecondsPerBall,
                    Notes = t.Notes,
                };
            }

            var session = vpm.SessionMinutes ?? DefaultSessionMinutes;
            var physical = vpm.PhysicalMinutes ?? 0;
            var theory = vpm.TheoryMinutes ?? 0;
            var psychology = vpm.PsychologyMinutes ?? 0;
            var throwMinutes = Math.Max(0, session - physical - theory - psychology);
            return new AthleteThrowTimeDto
            {
                AthleteId = athleteId,
                AthleteName = vpm.AthleteName,
                Category = vpm.Category,
                SecondsPerBall = vpm.SecondsPerBall,
                SessionMinutes = session,
                PhysicalMinutes = physical,
                TheoryMinutes = theory,
                PsychologyMinutes = psychology,
                ThrowMinutes = throwMinutes,
                CalculatedVpm = VpmFromTime(vpm.SecondsPerBall, throwMinutes),
                Vpm = vpm,
                LastTest = tests.Count > 0 ? Map(tests[0]) : null,
                History = tests.Select(Map).ToList(),
            };
        }

        // ══════════════════════════════════════════════════════════════
        // PLAN DEL MICROCICLO
        // ══════════════════════════════════════════════════════════════

        // ══════════════════════════════════════════════════════════════
        // SEMANA POR SECUENCIA
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// ES: Numera los días de entrenamiento (Día 1, Día 2…) y aplica las marcas. Con un festivo
        /// la secuencia corre: el contenido de ese día pasa al siguiente día de entrenamiento, el de
        /// ese al siguiente, etc. (el atleta no pierde siempre la sesión de mayor carga). Partido
        /// simulado y evaluación reemplazan la sesión de ese día (sin tandas) y el resto no se mueve.
        /// Devuelve los avisos (lo que no cupo).
        /// </summary>
        public static List<string> ApplySequence(List<MicroPlanDayDto> days, IReadOnlyDictionary<string, MicrocycleDayMark> marks)
        {
            var seq = 0;
            foreach (var d in days.Where(d => !d.Blocked && d.Throws > 0)) d.Sequence = ++seq;

            var notes = new List<string>();
            var queue = new Queue<MicroPlanDayDto>();
            foreach (var d in days)
            {
                marks.TryGetValue(Normalize(d.Day), out var mark);
                var trainable = !d.Blocked && d.Throws > 0;
                if (mark != null)
                {
                    d.Mark = mark.Kind;
                    d.MarkNote = mark.Note;
                }
                if (mark?.Kind == MicrocycleDayMark.Holiday)
                {
                    if (trainable) queue.Enqueue(CloneContent(d));
                    ClearDay(d, string.IsNullOrWhiteSpace(mark.Note) ? "Festivo: la sesión pasa al siguiente día" : mark.Note);
                    continue;
                }
                if (mark?.Kind is MicrocycleDayMark.SimulatedMatch or MicrocycleDayMark.Evaluation)
                {
                    // El partido o la evaluación ocupan ese día (son su carga): no hay tandas y el resto no se mueve.
                    ClearDay(d, mark.Kind == MicrocycleDayMark.SimulatedMatch ? "Partido simulado" : "Evaluación");
                    continue;
                }
                if (!trainable) continue;
                queue.Enqueue(CloneContent(d));
                CopyContent(queue.Dequeue(), d);
            }
            foreach (var left in queue)
                notes.Add($"El Día {left.Sequence} ({left.Throws} lanzamientos) no cabe esta semana: muévelo a otro día o márcalo para la próxima.");
            return notes;
        }

        private static MicroPlanDayDto CloneContent(MicroPlanDayDto d) => new()
        {
            Day = d.Day, Label = d.Label, Date = d.Date,
            Percent = d.Percent, Throws = d.Throws, Duration = d.Duration, OwnDiagonal = d.OwnDiagonal,
            Note = d.Note, Sequence = d.Sequence, PlannedRpe = d.PlannedRpe, ScheduledTime = d.ScheduledTime,
            Components = d.Components,
        };

        private static void CopyContent(MicroPlanDayDto from, MicroPlanDayDto to)
        {
            to.Percent = from.Percent;
            to.Throws = from.Throws;
            to.Duration = from.Duration;
            to.OwnDiagonal = from.OwnDiagonal;
            to.Sequence = from.Sequence;
            to.PlannedRpe = from.PlannedRpe;
            to.ScheduledTime = from.ScheduledTime;
            to.Components = from.Components;
            if (from.Day != to.Day) to.Note = $"Día {from.Sequence} (corrió desde el {from.Label.ToLowerInvariant()})";
        }

        private static void ClearDay(MicroPlanDayDto d, string note)
        {
            d.Percent = 0;
            d.Throws = 0;
            d.Duration = 0;
            d.Sequence = null;
            d.Note = note;
            d.Components = d.Components.Select(c => new MicroPlanComponentDto
            {
                // Copia sin ejercicios: los del día (si corrieron a otro) siguen intactos.
                Key = c.Key, Name = c.Name, Percent = 0, Throws = 0,
            }).ToList();
        }

        public async Task<ResponseContract<MicroDayMarkResultDto>> SetDayMarkAsync(
            Guid userId, bool isAdmin, Guid microcycleId, string day, MicroDayMarkDto? dto, CancellationToken ct = default)
        {
            var key = Normalize(day);
            if (!Days.Contains(key) && key != "domingo")
                return ResponseContract<MicroDayMarkResultDto>.Invalid("Día no válido.");
            var kind = Normalize(dto?.Kind);
            if (dto != null && !MicrocycleDayMark.Kinds.Contains(kind))
                return ResponseContract<MicroDayMarkResultDto>.Invalid("La marca debe ser festivo, partido_simulado o evaluacion.");

            var micro = await LoadMicroAsync(microcycleId, ct);
            if (micro is null) return ResponseContract<MicroDayMarkResultDto>.NotFound("El microciclo no existe.");
            if (!isAdmin && !await CanManageMacroAsync(userId, micro, ct))
                return ResponseContract<MicroDayMarkResultDto>.Forbidden("Solo el entrenador del macrociclo puede marcar días.");

            var existing = await context.MicrocycleDayMarks
                .FirstOrDefaultAsync(m => m.MicrocycleId == microcycleId && m.DayOfWeek == key, ct);
            var result = new MicroDayMarkResultDto();
            if (dto == null)
            {
                if (existing != null) context.MicrocycleDayMarks.Remove(existing);
                await context.SaveChangesAsync(ct);
                return ResponseContract<MicroDayMarkResultDto>.Ok(result, "Marca quitada.");
            }

            if (existing == null)
            {
                existing = new MicrocycleDayMark { MicrocycleId = microcycleId, DayOfWeek = key, CreatedById = userId };
                context.MicrocycleDayMarks.Add(existing);
            }
            existing.Kind = kind;
            existing.Note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim()[..Math.Min(200, dto.Note.Trim().Length)];

            // Festivo con sesiones ya programadas: la secuencia corre a los días de entrenamiento siguientes.
            if (kind == MicrocycleDayMark.Holiday)
            {
                var order = Days.Append("domingo").ToList();
                var from = order.IndexOf(key);
                var sessions = await context.TrainingSessions
                    .Where(s => s.MicrocycleId == microcycleId && s.Status == "programada")
                    .ToListAsync(ct);
                var groups = sessions
                    .Where(s => order.IndexOf(Normalize(s.DayOfWeek)) >= from)
                    .GroupBy(s => Normalize(s.DayOfWeek))
                    .OrderBy(g => order.IndexOf(g.Key))
                    .ToList();
                if (groups.Count > 0 && groups[0].Key == key)
                {
                    var slots = groups.Skip(1).Select(g => g.Key).ToList();
                    for (var i = 0; i < groups.Count; i++)
                    {
                        if (i < slots.Count)
                        {
                            foreach (var s in groups[i]) { s.DayOfWeek = slots[i]; s.UpdatedAt = DateTime.Now; }
                            result.Moved += groups[i].Count();
                        }
                        else
                        {
                            var seq = groups[i].First().Sequence;
                            result.Notes.Add($"La sesión del {DayLabels.GetValueOrDefault(groups[i].Key, groups[i].Key).ToLowerInvariant()}" +
                                             $"{(seq is null ? "" : $" (Día {seq})")} no tiene otro día esta semana: muévela o cancélala.");
                        }
                    }
                }
            }
            await context.SaveChangesAsync(ct);
            var label = kind switch
            {
                MicrocycleDayMark.Holiday => "Festivo marcado",
                MicrocycleDayMark.SimulatedMatch => "Partido simulado marcado",
                _ => "Evaluación marcada",
            };
            return ResponseContract<MicroDayMarkResultDto>.Ok(result,
                result.Moved > 0 ? $"{label}: {result.Moved} {(result.Moved == 1 ? "sesión corrió" : "sesiones corrieron")} al siguiente día." : $"{label}.");
        }

        /// <summary>
        /// ES: Una sesión ya creada como día del plan, para editarla en el planificador. Las tandas
        /// del mismo ejercicio se vuelven a juntar; los bloques teóricos no entran (se conservan).
        /// </summary>
        private static MicroPlanDayDto SessionAsDay(TrainingSession session, MicroPlanDayDto template, TechnicalNames names)
        {
            var day = new MicroPlanDayDto
            {
                Day = template.Day,
                Label = template.Label,
                Date = template.Date,
                OwnDiagonal = template.OwnDiagonal,
                Note = template.Note,
                Duration = session.Duration,
                PlannedRpe = session.PlannedRpe,
                ScheduledTime = session.ScheduledTime,
            };
            var custom = 0;
            foreach (var part in session.Parts.Where(p => p.QuizId == null).OrderBy(p => p.Order))
            {
                var partName = Normalize(part.Name);
                var key = ComponentKeys.FirstOrDefault(k => Normalize(names.Component(k)) == partName || Normalize(ComponentNames[k]) == partName)
                          ?? $"bloque-{++custom}";
                var comp = new MicroPlanComponentDto { Key = key, Name = ComponentNames.ContainsKey(key) ? names.Component(key) : part.Name };
                var ordered = part.Sections.OrderBy(x => x.CreatedAt).ThenBy(x => x.SetIndex ?? 0).ToList();
                foreach (var group in ordered.GroupBy(x => x.SetGroupId ?? x.SessionSectionId))
                {
                    var first = group.First();
                    var (code, name) = SplitSectionName(first.Name);
                    comp.Sections.Add(new MicroPlanSectionDto
                    {
                        Code = code,
                        Name = name,
                        Throws = group.Sum(x => x.PlannedThrows ?? x.NumberOfThrows),
                        OwnDiagonal = first.IsOwnDiagonal,
                        Modality = first.Modality,
                        Box = first.Box,
                        BallColor = first.BallColor,
                        Distance = first.Distance,
                        RightHandPercent = first.RightHandPercent,
                        Meters = first.Meters,
                        JackX = first.JackX,
                        JackY = first.JackY,
                        // Sesiones de antes de las tandas: el ejercicio quedó en una sola.
                        ThrowsPerSet = first.SetSize ?? 0,
                        GoalMode = first.GoalMode,
                        MinHitsPerSet = first.MinHits,
                        TargetHits = first.TargetHits,
                        PlayJson = first.PlayJson,
                    });
                }
                comp.Throws = comp.Sections.Sum(x => x.Throws);
                foreach (var sec in comp.Sections)
                    sec.Weight = comp.Throws == 0 ? 0 : Math.Round(sec.Throws * 1.0 / comp.Throws, 4);
                if (comp.Sections.Count > 0) day.Components.Add(comp);
            }
            day.Throws = day.Components.Sum(c => c.Throws);
            // Igual que en el plan: fracciones (0,85 = 85 % del VPM; parte del día de cada componente).
            day.Percent = Math.Round(session.ThrowPercentage / 100.0, 3);
            foreach (var c in day.Components)
                c.Percent = day.Throws == 0 ? 0 : Math.Round(c.Throws * 1.0 / day.Throws, 4);
            return day;
        }

        /// <summary>
        /// ES: Efectividad del atleta por código de ejercicio en los últimos 120 días (tandas con
        /// aciertos registrados). Sirve para avisar si una meta queda por debajo de su promedio.
        /// </summary>
        private async Task<List<ExerciseAverageDto>> ExerciseAveragesAsync(Guid athleteId, CancellationToken ct)
        {
            var since = DateTime.Today.AddDays(-120);
            var rows = await context.SessionSections.AsNoTracking()
                .Where(x => x.Hits != null && x.NumberOfThrows > 0 && x.EndTime != null && x.EndTime >= since &&
                            x.SessionPart!.TrainingSession!.Microcycle!.Macrocycle!.AthleteId == athleteId)
                .Select(x => new { x.Name, Hits = x.Hits!.Value, x.NumberOfThrows })
                .Take(5000)
                .ToListAsync(ct);
            return rows
                .Select(r => (Code: SplitSectionName(r.Name).Code, r.Hits, r.NumberOfThrows))
                .Where(r => r.Code.Length > 0)
                .GroupBy(r => r.Code, StringComparer.OrdinalIgnoreCase)
                .Select(g => new ExerciseAverageDto
                {
                    Code = g.Key,
                    Throws = g.Sum(r => r.NumberOfThrows),
                    Effectiveness = Math.Round(g.Sum(r => r.Hits) * 1.0 / g.Sum(r => r.NumberOfThrows), 4),
                })
                .Where(a => a.Throws >= 10)
                .OrderBy(a => a.Code)
                .ToList();
        }

        /// <summary>ES: Ejercicio en modo "solo aciertos" con meta válida.</summary>
        private static bool IsOpenGoal(MicroPlanSectionDto s) =>
            string.Equals(s.GoalMode?.Trim(), "aciertos", StringComparison.OrdinalIgnoreCase) && s.TargetHits is > 0;

        /// <summary>ES: "S2 · Arrime al jack" → ("S2", "Arrime al jack"); sin código → ("", nombre).</summary>
        internal static (string Code, string Name) SplitSectionName(string? text)
        {
            var value = (text ?? "").Trim();
            var i = value.IndexOf(" · ", StringComparison.Ordinal);
            if (i > 0 && i <= 8 && !value[..i].Contains(' ')) return (value[..i], value[(i + 3)..].Trim());
            return ("", value);
        }

        /// <summary>
        /// ES: Componentes y ejercicios de un día del plan como partes y tandas de una sesión.
        /// Cada ejercicio se divide en tandas según su tamaño (o el del equipo); las tandas del
        /// mismo ejercicio comparten SetGroupId.
        /// </summary>
        private static List<SessionPart> BuildParts(
            MicroPlanSaveDayDto day, Dictionary<MicroPlanSectionDto, SectionSetup.Values> setups,
            TechnicalNames names, int? teamSetSize)
        {
            var parts = new List<SessionPart>();
            var order = 1;
            // CreatedAt creciente: conserva el orden de los ejercicios (y de sus tandas) al leerlos.
            var stamp = DateTime.Now;
            foreach (var comp in day.Components)
            {
                var compSections = comp.Sections.Where(s => s.Throws > 0).ToList();
                if (compSections.Count == 0) continue;
                var key = Normalize(comp.Key);
                var part = new SessionPart
                {
                    SessionPartId = Guid.NewGuid(),
                    // Nombre vigente del catálogo técnico (lo define el administrador).
                    Name = ComponentNames.ContainsKey(key)
                        ? names.Component(key)
                        : (string.IsNullOrWhiteSpace(comp.Name) ? comp.Key : comp.Name),
                    Order = order++,
                    CreatedAt = DateTime.Now,
                };
                foreach (var s in compSections)
                {
                    // Solo aciertos: una sola tanda con tope (el volumen queda abierto dentro del saldo).
                    var open = IsOpenGoal(s);
                    var size = open ? 0 : Math.Clamp(s.ThrowsPerSet ?? teamSetSize ?? 0, 0, BocciaCoaching.Services.Training.SessionSets.MaxSize);
                    var sets = BocciaCoaching.Services.Training.SessionSets.Split(s.Throws, size, key == TwoByOne ? 2 : 1);
                    var group = Guid.NewGuid();
                    for (var i = 0; i < sets.Count; i++)
                    {
                        part.Sections.Add(new SessionSection
                        {
                            SessionSectionId = Guid.NewGuid(),
                            Name = string.IsNullOrWhiteSpace(s.Code) ? s.Name : $"{s.Code} · {names.Section(key, s.Code, s.Name)}",
                            NumberOfThrows = sets[i],
                            Status = "pendiente",
                            IsOwnDiagonal = key == Propulsion || s.OwnDiagonal,
                            Observation = key == Propulsion ? null : (s.OwnDiagonal ? "Diagonal propia" : "Con oponente"),
                            Modality = setups[s].Modality,
                            Box = setups[s].Box,
                            BallColor = setups[s].BallColor,
                            Distance = setups[s].Distance,
                            RightHandPercent = setups[s].RightHandPercent,
                            Meters = setups[s].Meters,
                            JackX = setups[s].JackX,
                            JackY = setups[s].JackY,
                            SetGroupId = group,
                            SetIndex = i + 1,
                            SetCount = sets.Count,
                            SetSize = size,
                            GoalMode = open ? "aciertos" : (s.MinHitsPerSet is > 0 ? "volumen" : null),
                            MinHits = open || s.MinHitsPerSet is not > 0 ? null : Math.Min(s.MinHitsPerSet.Value, sets[i]),
                            TargetHits = open ? s.TargetHits : null,
                            PlannedThrows = open ? sets[i] : null,
                            PlayJson = PlayScript.Clean(s.PlayJson).Json,
                            CreatedAt = stamp = stamp.AddMilliseconds(10),
                        });
                    }
                }
                parts.Add(part);
            }
            return parts;
        }

        private sealed record MicroInfo(
            Guid MicrocycleId, Guid MacrocycleId, int Number, DateTime StartDate, DateTime EndDate, string Type,
            string? PeriodName, string? MesocycleName, bool HasPeak,
            string MacroName, Guid AthleteId, string AthleteName, Guid CoachId, Guid TeamId,
            string? TrainingDistribution);

        private Task<MicroInfo?> LoadMicroAsync(Guid microcycleId, CancellationToken ct) =>
            context.Microcycles.AsNoTracking()
                .Where(m => m.MicrocycleId == microcycleId && m.Macrocycle != null)
                .Select(m => new MicroInfo(
                    m.MicrocycleId, m.MacrocycleId, m.Number, m.StartDate, m.EndDate, m.Type,
                    m.PeriodName, m.MesocycleName, m.HasPeakPerformance,
                    m.Macrocycle!.Name, m.Macrocycle.AthleteId, m.Macrocycle.AthleteName, m.Macrocycle.CoachId, m.Macrocycle.TeamId,
                    m.TrainingDistribution))
                .FirstOrDefaultAsync(ct);

        public async Task<ResponseContract<MicroPlanDto>> PreviewAsync(
            Guid userId, bool isAdmin, Guid microcycleId, int? vpm, string? type, CancellationToken ct = default, string? day = null, Guid? sessionId = null)
        {
            try
            {
                var micro = await LoadMicroAsync(microcycleId, ct);
                if (micro is null)
                    return ResponseContract<MicroPlanDto>.NotFound("El microciclo no existe.");
                if (!isAdmin && !await CanManageMacroAsync(userId, micro, ct))
                    return ResponseContract<MicroPlanDto>.Forbidden("Solo el entrenador del macrociclo puede planificar esta semana.");

                var start = micro.StartDate.Date;
                var end = micro.EndDate.Date;

                // ── Dónde estamos en el macrociclo ──
                var microStarts = await context.Microcycles.AsNoTracking()
                    .Where(m => m.MacrocycleId == micro.MacrocycleId)
                    .Select(m => m.StartDate)
                    .ToListAsync(ct);
                var meso = await context.Mesocycles.AsNoTracking()
                    .Where(m => m.MacrocycleId == micro.MacrocycleId && m.StartDate <= micro.StartDate && m.EndDate >= micro.StartDate)
                    .OrderBy(m => m.StartDate)
                    .Select(m => new { m.Name, m.Type, m.StartDate, m.EndDate })
                    .FirstOrDefaultAsync(ct);
                var period = await context.MacrocyclePeriods.AsNoTracking()
                    .Where(p => p.MacrocycleId == micro.MacrocycleId && p.StartDate <= micro.StartDate && p.EndDate >= micro.StartDate)
                    .OrderBy(p => p.StartDate)
                    .Select(p => new { p.Name, p.Type })
                    .FirstOrDefaultAsync(ct);
                var events = await context.MacrocycleEvents.AsNoTracking()
                    .Where(e => e.MacrocycleId == micro.MacrocycleId && e.EndDate >= micro.StartDate.Date && e.StartDate <= micro.EndDate.Date.AddDays(1))
                    .OrderBy(e => e.StartDate)
                    .Select(e => new MicroPlanEventDto { Name = e.Name, Type = e.Type, StartDate = e.StartDate, EndDate = e.EndDate })
                    .ToListAsync(ct);
                var nextCompetition = await context.MacrocycleEvents.AsNoTracking()
                    .Where(e => e.MacrocycleId == micro.MacrocycleId && e.Type == "competencia" && e.StartDate > micro.EndDate)
                    .OrderBy(e => e.StartDate)
                    .Select(e => new { e.Name, e.StartDate })
                    .FirstOrDefaultAsync(ct);

                var mesoWeeks = meso is null ? 0 : microStarts.Count(s => s.Date >= meso.StartDate.Date && s.Date <= meso.EndDate.Date);
                var weekInMeso = meso is null ? 0 : microStarts.Count(s => s.Date >= meso.StartDate.Date && s.Date <= start);

                // ── VPM ──
                var vpmInfo = (await VpmForAsync(new[] { micro.AthleteId }, ct)).FirstOrDefault();
                var baseVpm = vpmInfo?.BaseVpm ?? SuggestedVpm(null);
                var (stageFactor, stageLabel) = StageFactor(meso?.Type, period?.Type);
                var progression = ProgressionFactor(meso?.Type, weekInMeso, mesoWeeks);
                var finalVpm = vpm is > 0 and <= MaxVpm
                    ? vpm.Value
                    : (int)(Math.Round(baseVpm * stageFactor * progression / 10.0) * 10);

                // ── Cargas planificadas en el macrociclo para esta semana ──
                // La distribución de la semana manda: con la prueba de tiempo, los lanzamientos al
                // 100 % y el reparto por componente salen de ella (lo mismo que muestra el macro).
                var macroLoad = MacroLoad(micro.TrainingDistribution, vpmInfo);
                double[]? macroShares = null;
                if (macroLoad != null)
                {
                    var dist = ParseDistribution(micro.TrainingDistribution)!;
                    macroShares = new[] { dist.FisicaEspecial, dist.Tecnica, dist.Tactica };
                    if (macroLoad.Throws is > 0 && vpm is not (> 0 and <= MaxVpm))
                    {
                        finalVpm = Math.Min(MaxVpm, macroLoad.Throws.Value);
                        stageLabel = "Según el macrociclo";
                        stageFactor = 1;
                        progression = 1;
                    }
                }

                // ── Plantilla ──
                var typeKey = Normalize(string.IsNullOrWhiteSpace(type) ? micro.Type : type);
                if (!TypeKeys.Contains(typeKey)) typeKey = "ordinario";
                var custom = await CustomTemplatesAsync(micro.CoachId, ct);
                if (userId != micro.CoachId)
                {
                    // Si planifica otro entrenador del equipo, se usan sus plantillas.
                    foreach (var kv in await CustomTemplatesAsync(userId, ct)) custom[kv.Key] = kv.Value;
                }
                // Nombres de componentes y ejercicios definidos por el administrador.
                var template = (await catalog.GetNamesAsync(ct)).Apply(custom.TryGetValue(typeKey, out var c) ? c : Default(typeKey));
                var (tilt, focus) = MesocycleFocus(meso?.Type);
                if (macroShares != null) focus = "Reparto de la distribución del macrociclo para esta semana";

                // ── Notas de contexto ──
                var notes = new List<string>();
                if (micro.HasPeak) notes.Add("Semana de pico de rendimiento: cuida el volumen y prioriza la calidad.");
                if (meso is not null && mesoWeeks > 0) notes.Add($"Semana {weekInMeso} de {mesoWeeks} del {meso.Name}.");
                if (progression < 1) notes.Add($"Carga progresiva: esta semana se trabaja al {progression:P0} del VPM de la etapa.");
                if (nextCompetition is not null)
                {
                    var weeks = Math.Max(1, (int)Math.Ceiling((nextCompetition.StartDate.Date - end).TotalDays / 7.0));
                    notes.Add($"Próxima competencia: {nextCompetition.Name} en {weeks} {(weeks == 1 ? "semana" : "semanas")}.");
                }
                if (events.Any(e => Normalize(e.Type) == "evaluacion"))
                    notes.Add("Hay una evaluación esta semana: programa las pruebas en un día de volumen moderado.");
                if (vpmInfo?.IsSuggested == true)
                    notes.Add("El VPM del atleta es el sugerido por categoría; ajústalo en su perfil para personalizar la carga.");

                // ── Días ──
                var days = new List<MicroPlanDayDto>();
                for (var i = 0; i < Days.Length; i++)
                {
                    var dayKey = Days[i];
                    var date = start.AddDays(i);
                    var td = template.Days.FirstOrDefault(d => Normalize(d.Day) == dayKey)
                             ?? Default(typeKey).Days[i];
                    var percent = td.Percent;
                    string? note = null;
                    var blocked = false;

                    bool On(DateTime d, string evType) => events.Any(e =>
                        Normalize(e.Type) == evType && e.StartDate.Date <= d && e.EndDate.Date >= d);

                    if (On(date, "competencia"))
                    {
                        var name = events.First(e => Normalize(e.Type) == "competencia" && e.StartDate.Date <= date && e.EndDate.Date >= date).Name;
                        percent = 0;
                        blocked = true;
                        note = $"Competencia: {name}";
                    }
                    else if (On(date, "descanso"))
                    {
                        percent = 0;
                        blocked = true;
                        note = "Descanso programado";
                    }
                    else if (On(date.AddDays(1), "competencia") && percent > 0.3)
                    {
                        percent = 0.3;
                        note = "Día previo a competencia: solo activación (30 % del VPM)";
                    }
                    else if (On(date, "evaluacion"))
                    {
                        note = "Día de evaluación";
                    }

                    var built = BuildDay(dayKey, date, percent, td, template, tilt, finalVpm, blocked, note, macroShares);
                    // Con la prueba de tiempo, la duración sale de lo que tarda el atleta en cada bola
                    // más los minutos de física general, teórica y psicológica (los del macro si los hay).
                    if (vpmInfo?.SecondsPerBall is > 0 && built.Throws > 0)
                        built.Duration = SessionDuration(built.Throws, vpmInfo.SecondsPerBall.Value,
                            macroLoad?.NonThrowMinutes ?? vpmInfo.NonThrowMinutes);
                    days.Add(built);
                }

                // Nueva sesión del domingo: se planifica como el sábado de la plantilla.
                if (Normalize(day) == "domingo")
                {
                    var sunday = start.AddDays(6);
                    var td = template.Days.FirstOrDefault(d => Normalize(d.Day) == "sabado") ?? Default(typeKey).Days[^1];
                    var blocked = events.Any(e => Normalize(e.Type) is "competencia" or "descanso"
                                                  && e.StartDate.Date <= sunday && e.EndDate.Date >= sunday);
                    var built = BuildDay("sabado", sunday, blocked ? 0 : td.Percent, td, template, tilt, finalVpm,
                        blocked, blocked ? "Hay una competencia o un descanso programado" : null, macroShares);
                    built.Day = "domingo";
                    built.Label = "Domingo";
                    if (vpmInfo?.SecondsPerBall is > 0 && built.Throws > 0)
                        built.Duration = SessionDuration(built.Throws, vpmInfo.SecondsPerBall.Value,
                            macroLoad?.NonThrowMinutes ?? vpmInfo.NonThrowMinutes);
                    days.Add(built);
                }

                // ── Sesiones existentes ──
                var existing = await context.TrainingSessions.AsNoTracking()
                    .Where(s => s.MicrocycleId == microcycleId)
                    .Select(s => new MicroPlanExistingDto
                    {
                        TrainingSessionId = s.TrainingSessionId,
                        Day = s.DayOfWeek,
                        Status = s.Status,
                        Throws = (int)(s.TotalThrowsBase * s.ThrowPercentage / 100),
                        Sequence = s.Sequence,
                    })
                    .ToListAsync(ct);

                // ── Secuencia de la semana (Día 1, Día 2…) y días marcados ──
                // El saldo (100 %) es lo que el macro le da a la semana, antes de los festivos.
                var weekTarget = days.Where(d => d.Day != "domingo").Sum(d => d.Throws);
                var marks = await context.MicrocycleDayMarks.AsNoTracking()
                    .Where(m => m.MicrocycleId == microcycleId).ToListAsync(ct);
                var sequenceNotes = ApplySequence(days, marks.ToDictionary(m => Normalize(m.DayOfWeek), m => m));

                // ── Editar una sesión: su día viene con lo que tiene hoy, no con la plantilla ──
                if (sessionId is { } editId)
                {
                    var editing = await context.TrainingSessions.AsNoTracking()
                        .Include(s => s.Parts).ThenInclude(p => p.Sections)
                        .FirstOrDefaultAsync(s => s.TrainingSessionId == editId && s.MicrocycleId == microcycleId, ct);
                    if (editing is null)
                        return ResponseContract<MicroPlanDto>.NotFound("La sesión no existe en esta semana.");
                    var key = Normalize(editing.DayOfWeek);
                    var index = days.FindIndex(d => Normalize(d.Day) == key);
                    if (index < 0)
                        return ResponseContract<MicroPlanDto>.Invalid("Abre la semana con el día de la sesión para editarla.");
                    days[index] = SessionAsDay(editing, days[index], await catalog.GetNamesAsync(ct));
                }
                var teamSetSize = await context.TeamTrainingSettings.AsNoTracking()
                    .Where(t => t.TeamId == micro.TeamId).Select(t => t.ThrowsPerSet).FirstOrDefaultAsync(ct);
                var averages = await ExerciseAveragesAsync(micro.AthleteId, ct);

                var plan = new MicroPlanDto
                {
                    MicrocycleId = micro.MicrocycleId,
                    MacrocycleId = micro.MacrocycleId,
                    MacrocycleName = micro.MacroName,
                    AthleteId = micro.AthleteId,
                    AthleteName = micro.AthleteName,
                    Context = new MicroPlanContextDto
                    {
                        WeekNumber = micro.Number,
                        TotalWeeks = microStarts.Count,
                        StartDate = micro.StartDate,
                        EndDate = micro.EndDate,
                        MicrocycleType = micro.Type,
                        PeriodName = period?.Name ?? micro.PeriodName,
                        PeriodType = period?.Type,
                        MesocycleName = meso?.Name ?? micro.MesocycleName,
                        MesocycleType = meso?.Type,
                        WeekInMesocycle = weekInMeso,
                        MesocycleWeeks = mesoWeeks,
                        HasPeakPerformance = micro.HasPeak,
                        Focus = focus,
                        Notes = notes,
                        Events = events,
                    },
                    Vpm = new MicroPlanVpmDto
                    {
                        Base = baseVpm,
                        BaseIsSuggested = vpmInfo?.IsSuggested ?? true,
                        BaseSource = vpmInfo?.Source ?? "Sugerido",
                        StageFactor = stageFactor,
                        StageLabel = stageLabel,
                        ProgressionFactor = progression,
                        Final = finalVpm,
                        IsOverride = vpm is > 0 and <= MaxVpm,
                    },
                    TemplateKey = typeKey,
                    TemplateName = template.Name,
                    TemplateIsCustom = template.IsCustom,
                    Days = days,
                    DefaultThrowsPerSet = teamSetSize,
                    WeekTarget = weekTarget,
                    SequenceNotes = sequenceNotes,
                    DoubleLoad = await doubleLoad.WeekAsync(micro.AthleteId, micro.TeamId, start, ct),
                    ExerciseAverages = averages,
                    EditingSessionId = sessionId,
                    WeekThrows = days.Sum(d => d.Throws),
                    Existing = existing,
                    MacroLoad = macroLoad,
                    // Alertas para la fecha de la semana (o hoy si ya empezó).
                    Alerts = await alerts.ForAthleteAsync(micro.AthleteId, start < DateTime.Today ? DateTime.Today : start, ct),
                };
                return ResponseContract<MicroPlanDto>.Ok(plan, "Plan del microciclo");
            }
            catch (Exception e)
            {
                logger.LogError(e, "Error al generar el plan del microciclo {Micro}", microcycleId);
                return ResponseContract<MicroPlanDto>.Fail("No se pudo generar el plan de la semana.");
            }
        }

        private static MicroPlanDayDto BuildDay(
            string dayKey, DateTime date, double percent, MicroTemplateDayDto td, MicroTemplateDto template,
            double[] tilt, int vpm, bool blocked, string? note, double[]? macroShares = null)
        {
            var throws = (int)Math.Round(vpm * percent, MidpointRounding.AwayFromZero);

            var shares = ComponentKeys.Select((k, i) =>
                Math.Max(0, td.Components.FirstOrDefault(c => c.Key == k)?.Percent ?? 0) * tilt[i]).ToArray();
            if (macroShares != null && macroShares.Sum() > 0)
            {
                // Física específica → propulsión, técnica → SAREMAS+, táctica → 2x1 y escenarios
                // (repartida entre los dos como en la plantilla del día).
                var tactical = shares[2] + shares[3];
                var twoByOne = tactical > 0 ? shares[2] / tactical : 0.5;
                shares = new[] { macroShares[0], macroShares[1], macroShares[2] * twoByOne, macroShares[2] * (1 - twoByOne) };
            }
            var sum = shares.Sum();
            var percents = shares.Select(s => sum > 0 ? s / sum : 0).ToArray();
            var componentThrows = Distribute(throws, percents);
            EvenTwoByOne(componentThrows, percents);

            var components = ComponentKeys.Select((k, i) =>
            {
                var def = template.Components.FirstOrDefault(c => c.Key == k) ?? Default("ordinario").Components.First(c => c.Key == k);
                var weights = def.Sections.Select(s => s.Weight).ToArray();
                // 2x1: cada repetición son dos lanzamientos, así que el volumen de cada ejercicio es par.
                var sectionThrows = k == TwoByOne
                    ? Distribute(componentThrows[i] / 2, weights).Select(t => t * 2).ToArray()
                    : Distribute(componentThrows[i], weights);
                return new MicroPlanComponentDto
                {
                    Key = k,
                    Name = string.IsNullOrWhiteSpace(def.Name) ? ComponentNames[k] : def.Name,
                    Percent = Math.Round(percents[i], 4),
                    Throws = componentThrows[i],
                    Sections = def.Sections.Select((s, j) => new MicroPlanSectionDto
                    {
                        Code = s.Code,
                        Name = s.Name,
                        Throws = sectionThrows[j],
                        Weight = s.Weight,
                        // La propulsión es técnica individual: siempre en diagonal propia.
                        OwnDiagonal = k == Propulsion || td.OwnDiagonal,
                        // Montaje por defecto: individual, bolas rojas desde el cajón 3.
                        Modality = SectionSetup.Individual,
                        BallColor = "roja",
                        Box = SectionSetup.DefaultBox(SectionSetup.Individual, "roja"),
                    }).ToList(),
                };
            }).ToList();

            return new MicroPlanDayDto
            {
                Day = dayKey,
                Label = DayLabels[dayKey],
                Date = date,
                Percent = Math.Round(percent, 3),
                Throws = throws,
                Duration = EstimatedDuration(throws),
                OwnDiagonal = td.OwnDiagonal,
                Blocked = blocked,
                Note = note,
                Components = components,
            };
        }

        /// <summary>
        /// ES: Deja par el volumen del 2x1 (cada repetición son dos lanzamientos). El lanzamiento
        /// sobrante pasa al componente con más peso del día.
        /// </summary>
        private static void EvenTwoByOne(int[] componentThrows, double[] percents)
        {
            var i = Array.IndexOf(ComponentKeys, TwoByOne);
            if (i < 0 || componentThrows[i] % 2 == 0) return;
            var target = Enumerable.Range(0, componentThrows.Length)
                .Where(j => j != i && percents[j] > 0)
                .OrderByDescending(j => percents[j])
                .DefaultIfEmpty(-1)
                .First();
            if (target < 0)
            {
                componentThrows[i]--;
                return;
            }
            componentThrows[i]--;
            componentThrows[target]++;
        }

        public async Task<ResponseContract<MicroPlanSaveResultDto>> SaveAsync(
            Guid userId, bool isAdmin, Guid microcycleId, MicroPlanSaveDto dto, CancellationToken ct = default)
        {
            try
            {
                if (dto.Vpm <= 0 || dto.Vpm > MaxVpm)
                    return ResponseContract<MicroPlanSaveResultDto>.Invalid($"El VPM debe estar entre 1 y {MaxVpm}.");
                if (dto.Days.Count == 0)
                    return ResponseContract<MicroPlanSaveResultDto>.Invalid("El plan no tiene días.");

                // Valida el montaje (modalidad, cajón, color, distancia, mano) antes de tocar nada.
                var setups = new Dictionary<MicroPlanSectionDto, SectionSetup.Values>();
                foreach (var s in dto.Days.SelectMany(d => d.Components).SelectMany(c => c.Sections))
                {
                    var (values, error) = SectionSetup.Validate(s.Modality, s.Box, s.BallColor, s.Distance, s.RightHandPercent, s.Meters, s.JackX, s.JackY);
                    if (error != null)
                        return ResponseContract<MicroPlanSaveResultDto>.Invalid($"{s.Code} {s.Name}: {error}");
                    if (IsOpenGoal(s) && s.TargetHits > s.Throws)
                        return ResponseContract<MicroPlanSaveResultDto>.Invalid(
                            $"{s.Code} {s.Name}: los aciertos pedidos ({s.TargetHits}) no pueden ser más que el tope de lanzamientos ({s.Throws}).");
                    if (s.MinHitsPerSet is < 0)
                        return ResponseContract<MicroPlanSaveResultDto>.Invalid($"{s.Code} {s.Name}: los aciertos mínimos no pueden ser negativos.");
                    setups[s] = values;
                }

                var micro = await LoadMicroAsync(microcycleId, ct);
                if (micro is null)
                    return ResponseContract<MicroPlanSaveResultDto>.NotFound("El microciclo no existe.");
                if (!isAdmin && !await CanManageMacroAsync(userId, micro, ct))
                    return ResponseContract<MicroPlanSaveResultDto>.Forbidden("Solo el entrenador del macrociclo puede planificar esta semana.");

                // Doble carga: los días con la Selección necesitan su autorización.
                var selection = await doubleLoad.WeekAsync(micro.AthleteId, micro.TeamId, micro.StartDate, ct);
                var blockedDays = dto.Days
                    .Where(d => d.Components.SelectMany(c => c.Sections).Sum(s => Math.Max(0, s.Throws)) > 0)
                    .Select(d => selection.FirstOrDefault(x => x.Day == Normalize(d.Day) && x.Blocked))
                    .Where(x => x != null)
                    .Select(x => x!)
                    .ToList();
                if (dto.SessionId != null)
                {
                    // Al editar una sesión solo cuenta su día.
                    var editDay = await context.TrainingSessions.AsNoTracking()
                        .Where(s => s.TrainingSessionId == dto.SessionId).Select(s => s.DayOfWeek).FirstOrDefaultAsync(ct);
                    blockedDays = blockedDays.Where(x => x.Day == Normalize(editDay)).ToList();
                }
                if (blockedDays.Count > 0)
                {
                    var list = string.Join("; ", blockedDays.Select(x =>
                        $"{DoubleLoadService.DateLabel(x.Date)} ({x.Detail.ToLowerInvariant()} con {x.NationalTeamName}" +
                        (x.Status == DoubleLoadRequest.Pending ? ", autorización pendiente" :
                         x.Status == DoubleLoadRequest.Rejected ? ", autorización rechazada" : "") + ")"));
                    return ResponseContract<MicroPlanSaveResultDto>.Invalid(
                        $"Doble carga: el atleta tiene compromiso con la Selección el {list}. Pide autorización o deja ese día sin lanzamientos.");
                }

                var existing = await context.TrainingSessions
                    .Include(s => s.Parts).ThenInclude(p => p.Sections)
                    .Where(s => s.MicrocycleId == microcycleId)
                    .ToListAsync(ct);

                var result = new MicroPlanSaveResultDto();
                var created = new List<TrainingSession>();
                var names = await catalog.GetNamesAsync(ct);
                // Lanzamientos por tanda por defecto del equipo (cada ejercicio puede cambiarlo).
                var teamSetSize = await context.TeamTrainingSettings.AsNoTracking()
                    .Where(t => t.TeamId == micro.TeamId).Select(t => t.ThrowsPerSet).FirstOrDefaultAsync(ct);

                TrainingSession? editing = null;
                var edited = false;
                if (dto.SessionId is { } editId)
                {
                    editing = existing.FirstOrDefault(s => s.TrainingSessionId == editId);
                    if (editing is null)
                        return ResponseContract<MicroPlanSaveResultDto>.NotFound("La sesión no existe en esta semana.");
                    if (Normalize(editing.Status) != "programada")
                        return ResponseContract<MicroPlanSaveResultDto>.Invalid("La sesión ya empezó: no se puede editar.");
                }

                foreach (var day in dto.Days)
                {
                    var dayKey = Normalize(day.Day);
                    if (!Days.Contains(dayKey) && dayKey != "domingo") continue;
                    var label = DayLabels.GetValueOrDefault(dayKey, "Domingo");

                    var sections = day.Components.SelectMany(c => c.Sections).Where(s => s.Throws > 0).ToList();
                    var total = sections.Sum(s => s.Throws);
                    if (total <= 0) continue;

                    // Editar una sesión ya creada: se reescriben sus componentes en la misma sesión
                    // (mismo id, notificaciones y comentarios), solo si todavía no empezó.
                    if (editing != null)
                    {
                        if (dayKey != Normalize(editing.DayOfWeek)) continue;
                        if (Normalize(editing.Status) != "programada")
                            return ResponseContract<MicroPlanSaveResultDto>.Invalid("La sesión ya empezó: no se puede editar.");
                        var editPercent = Math.Round(total * 100.0 / dto.Vpm, 2);
                        editing.Duration = day.Duration > 0 ? day.Duration : EstimatedDuration(total);
                        editing.ThrowPercentage = Math.Clamp(editPercent, 0, 100);
                        editing.TotalThrowsBase = editPercent > 100 ? total : dto.Vpm;
                        if (day.PlannedRpe is >= 0 and <= 10 && day.PlannedRpe != editing.PlannedRpe)
                        {
                            editing.PlannedRpe = day.PlannedRpe;
                            editing.PlannedRpeAt = DateTime.Now;
                        }
                        editing.ScheduledTime = Utils.SessionTime.Normalize(day.ScheduledTime);
                        editing.UpdatedAt = DateTime.Now;
                        // Los bloques teóricos (cuestionarios) se conservan después de los prácticos.
                        var practical = editing.Parts.Where(p => p.QuizId == null).ToList();
                        foreach (var part in practical) context.RemoveRange(part.Sections);
                        context.RemoveRange(practical);
                        var built = BuildParts(day, setups, names, teamSetSize);
                        foreach (var part in built)
                        {
                            part.TrainingSessionId = editing.TrainingSessionId;
                            context.SessionParts.Add(part);
                        }
                        var next = built.Count + 1;
                        foreach (var theory in editing.Parts.Where(p => p.QuizId != null).OrderBy(p => p.Order))
                            theory.Order = next++;
                        result.Replaced = 1;
                        result.SessionIds.Add(editing.TrainingSessionId);
                        edited = true;
                        break;
                    }

                    var sameDay = dto.Append
                        ? new List<TrainingSession>()
                        : existing.Where(s => Normalize(s.DayOfWeek) == dayKey).ToList();
                    if (sameDay.Any(s => Normalize(s.Status) != "programada"))
                    {
                        result.Skipped.Add($"{label}: ya tiene una sesión iniciada o terminada.");
                        continue;
                    }
                    if (sameDay.Count > 0 && !dto.ReplaceExisting)
                    {
                        result.Skipped.Add($"{label}: ya tiene una sesión programada.");
                        continue;
                    }
                    foreach (var old in sameDay)
                    {
                        foreach (var part in old.Parts) context.RemoveRange(part.Sections);
                        context.RemoveRange(old.Parts);
                        context.TrainingSessions.Remove(old);
                        result.Replaced++;
                    }

                    // % del VPM según los lanzamientos realmente asignados (pueden haberse editado).
                    var percent = Math.Round(total * 100.0 / dto.Vpm, 2);
                    var session = new TrainingSession
                    {
                        TrainingSessionId = Guid.NewGuid(),
                        MicrocycleId = microcycleId,
                        DayOfWeek = dayKey,
                        Duration = day.Duration > 0 ? day.Duration : EstimatedDuration(total),
                        Status = "programada",
                        ThrowPercentage = Math.Clamp(percent, 0, 100),
                        TotalThrowsBase = percent > 100 ? total : dto.Vpm,
                        CreatedAt = DateTime.Now,
                        PlannedRpe = day.PlannedRpe is >= 0 and <= 10 ? day.PlannedRpe : null,
                        PlannedRpeAt = day.PlannedRpe is >= 0 and <= 10 ? DateTime.Now : null,
                        ScheduledTime = Utils.SessionTime.Normalize(day.ScheduledTime),
                        Sequence = day.Sequence is > 0 ? day.Sequence : null,
                    };
                    foreach (var part in BuildParts(day, setups, names, teamSetSize))
                        session.Parts.Add(part);

                    context.TrainingSessions.Add(session);
                    created.Add(session);
                }

                if (editing != null)
                {
                    if (!edited)
                        return ResponseContract<MicroPlanSaveResultDto>.Invalid("El plan no tiene lanzamientos para el día de la sesión.");
                    await context.SaveChangesAsync(ct);
                    return ResponseContract<MicroPlanSaveResultDto>.Ok(result, "Sesión actualizada.");
                }

                await context.SaveChangesAsync(ct);
                result.Created = created.Count;
                result.SessionIds = created.Select(s => s.TrainingSessionId).ToList();
                await notifier.SessionsPlannedAsync(microcycleId, userId, result.Created, ct);

                var message = result.Created == 0
                    ? "No se creó ninguna sesión."
                    : $"Se {(result.Created == 1 ? "creó 1 sesión" : $"crearon {result.Created} sesiones")} para la semana {micro.Number}.";
                return ResponseContract<MicroPlanSaveResultDto>.Ok(result, message);
            }
            catch (Exception e)
            {
                logger.LogError(e, "Error al guardar el plan del microciclo {Micro}", microcycleId);
                return ResponseContract<MicroPlanSaveResultDto>.Fail("No se pudieron crear las sesiones de la semana.");
            }
        }

        // ══════════════════════════════════════════════════════════════
        // PERMISOS
        // ══════════════════════════════════════════════════════════════

        // ══════════════════════════════════════════════════════════════
        // CARGAS DEL MACROCICLO Y ALERTAS
        // ══════════════════════════════════════════════════════════════

        private static TrainingDistributionDto? ParseDistribution(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                var d = JsonSerializer.Deserialize<TrainingDistributionDto>(json, JsonOptions);
                if (d == null) return null;
                var sum = d.FisicaGeneral + d.FisicaEspecial + d.Tecnica + d.Tactica + d.Teorica + d.Psicologica;
                return sum > 0 ? d : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>
        /// ES: Convierte la distribución de la semana en una sesión al 100 % con la misma regla del
        /// detalle del macrociclo: minutos = % × sesión de referencia; lanzamientos = minutos × 60 /
        /// segundos por bola.
        /// </summary>
        private static MicroPlanMacroLoadDto? MacroLoad(string? json, AthleteVpmDto? vpm)
        {
            var d = ParseDistribution(json);
            if (d == null) return null;
            var session = vpm?.SessionMinutes is > 0 ? vpm.SessionMinutes.Value : DefaultSessionMinutes;
            var spb = vpm?.SecondsPerBall is > 0 ? vpm.SecondsPerBall : null;

            int? Throws(double share) => spb == null ? null : (int)Math.Round(share * session * 60 / spb.Value);
            int Minutes(double share) => (int)Math.Round(share * session);

            var items = new List<MicroPlanMacroItemDto>
            {
                new() { Key = "fisicaGeneral", Label = "Física general", Percent = d.FisicaGeneral, Minutes = Minutes(d.FisicaGeneral) },
                new() { Key = "fisicaEspecial", Label = "Física específica", Percent = d.FisicaEspecial, Minutes = Minutes(d.FisicaEspecial), Throws = Throws(d.FisicaEspecial), Components = { Propulsion } },
                new() { Key = "tecnica", Label = "Técnica", Percent = d.Tecnica, Minutes = Minutes(d.Tecnica), Throws = Throws(d.Tecnica), Components = { Saremas } },
                new() { Key = "tactica", Label = "Táctica", Percent = d.Tactica, Minutes = Minutes(d.Tactica), Throws = Throws(d.Tactica), Components = { TwoByOne, Scenarios } },
                new() { Key = "teorica", Label = "Teórica", Percent = d.Teorica, Minutes = Minutes(d.Teorica) },
                new() { Key = "psicologica", Label = "Psicológica", Percent = d.Psicologica, Minutes = Minutes(d.Psicologica) },
            };
            var throwShare = d.FisicaEspecial + d.Tecnica + d.Tactica;
            return new MicroPlanMacroLoadDto
            {
                Matches = spb != null && throwShare > 0,
                SessionMinutes = session,
                SecondsPerBall = spb,
                Throws = spb == null || throwShare <= 0 ? null : Throws(throwShare),
                NonThrowMinutes = Minutes(d.FisicaGeneral) + Minutes(d.Teorica) + Minutes(d.Psicologica),
                Note = spb == null
                    ? "Haz la prueba de tiempo de 10 bolas para que los lanzamientos salgan exactos del macrociclo. Mientras tanto se usa el VPM del atleta con el reparto del macro."
                    : null,
                Items = items,
            };
        }

        public async Task<ResponseContract<PlanningAlertsDto>> AlertsAsync(
            Guid userId, bool isAdmin, Guid athleteId, DateTime? date, CancellationToken ct = default)
        {
            if (!isAdmin && userId != athleteId && !await CanManageAthleteAsync(userId, athleteId, ct))
                return ResponseContract<PlanningAlertsDto>.Forbidden("Solo los entrenadores del atleta pueden ver sus alertas.");
            var data = await alerts.ForAthleteAsync(athleteId, date ?? DateTime.Today, ct);
            return ResponseContract<PlanningAlertsDto>.Ok(data, "Alertas de planificación");
        }

        private async Task<bool> CanManageMacroAsync(Guid userId, MicroInfo micro, CancellationToken ct) =>
            micro.CoachId == userId || await IsCoachOfTeamAsync(userId, micro.TeamId, ct);

        private Task<bool> IsCoachOfTeamAsync(Guid userId, Guid teamId, CancellationToken ct) =>
            context.Teams.AnyAsync(t => t.TeamId == teamId &&
                (t.CoachId == userId ||
                 context.TeamsUsers.Any(c => c.TeamId == teamId && c.UserId == userId && c.Status &&
                                             c.User!.UserRoles!.Any(ur => ur.RolId == RoleIds.Coach))), ct);

        /// <summary>ES: Entrenador de algún equipo del atleta o de alguno de sus macrociclos.</summary>
        private async Task<bool> CanManageAthleteAsync(Guid userId, Guid athleteId, CancellationToken ct)
        {
            if (await context.Macrocycles.AnyAsync(m => m.AthleteId == athleteId && m.CoachId == userId &&
                    context.TeamsUsers.Any(tu => tu.TeamId == m.TeamId && tu.UserId == athleteId), ct))
                return true;
            var teamIds = await context.TeamsUsers.AsNoTracking()
                .Where(tu => tu.UserId == athleteId && tu.Status)
                .Select(tu => tu.TeamId)
                .ToListAsync(ct);
            foreach (var teamId in teamIds)
                if (await IsCoachOfTeamAsync(userId, teamId, ct))
                    return true;
            return false;
        }
    }
}
