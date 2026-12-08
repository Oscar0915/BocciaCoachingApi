using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Session;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace BocciaCoaching.Services.Training
{
    public interface ILiveTrainingService
    {
        Task<ResponseContract<List<LiveTrainingSummaryDto>>> BoardAsync(Guid coachId, TimeZoneInfo zone, CancellationToken ct = default);
        Task<ResponseContract<LiveTrainingDto>> GetAsync(Guid coachId, Guid sessionId, TimeZoneInfo zone, CancellationToken ct = default);
        Task<ResponseContract<LivePartDto>> RateAsync(Guid coachId, Guid partId, CoachPartRatingDto dto, CancellationToken ct = default);
        Task<ResponseContract<RatingComparisonDto>> ComparisonAsync(Guid coachId, Guid athleteId, DateTime? from, DateTime? to, CancellationToken ct = default);
        Task<ResponseContract<SessionTimeDto>> SetTimeAsync(Guid coachId, Guid sessionId, SessionTimeDto dto, CancellationToken ct = default);
        Task<ResponseContract<LiveSectionDto>> SetCoachHitsAsync(Guid coachId, Guid sectionId, CoachHitsDto dto, CancellationToken ct = default);
        /// <summary>ES: Atleta de la sesión, bloque o tanda, si es de los atletas del entrenador.</summary>
        Task<Guid?> AthleteForAsync(Guid coachId, Guid? sessionId, Guid? partId, Guid? sectionId, CancellationToken ct = default);
        Task<ResponseContract<PlannedRpeDto>> SetPlannedRpeAsync(Guid coachId, Guid sessionId, PlannedRpeDto dto, CancellationToken ct = default);
        Task<ResponseContract<IntensityCalibrationDto>> CalibrationAsync(Guid coachId, Guid? athleteId, Guid? teamId, DateTime? from, DateTime? to, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Seguimiento en vivo de los entrenamientos para el entrenador: tablero con las sesiones en curso,
    /// las de hoy sin iniciar y las terminadas hace poco; detalle de cada una; calificación del entrenador
    /// por bloque (RPE observado y calidad de ejecución) y comparación con lo que reportó el atleta.
    /// El entrenador ve las sesiones de los macrociclos que creó y de los equipos que entrena.
    /// </summary>
    public sealed class LiveTrainingService(
        ApplicationDbContext context,
        TimeProvider timeProvider,
        IMemoryCache cache) : ILiveTrainingService
    {
        /// <summary>ES: Los equipos del entrenador se consultan en cada sondeo (cada pocos segundos): se guardan 60 s.</summary>
        private static readonly TimeSpan TeamsCacheTtl = TimeSpan.FromSeconds(60);

        private const string Done = "terminada";
        private const string Skipped = "no_realizada";
        private static readonly TimeSpan IdleAfter = TimeSpan.FromMinutes(15);

        private static string Norm(string? s) => (s ?? "").Trim().ToLowerInvariant();
        private static bool IsInProgress(string? s) => Norm(s) is "en_proceso" or "enproceso";
        private static bool IsFinished(string? s) => Norm(s) is "finalizada" or "terminada";

        // ══════════════════════════════════════════════════════════════
        // TABLERO
        // ══════════════════════════════════════════════════════════════

        public async Task<ResponseContract<List<LiveTrainingSummaryDto>>> BoardAsync(Guid coachId, TimeZoneInfo zone, CancellationToken ct = default)
        {
            var teams = await CoachTeamsAsync(coachId, ct);
            var now = DateTime.Now;
            var today = Today(zone);

            // Solo las sesiones del día de hoy (de la semana en curso y luego por su día).
            var sessions = await Visible(coachId, teams)
                .Where(s => s.Status != "cancelada" &&
                            s.Microcycle!.StartDate <= today && s.Microcycle.StartDate >= today.AddDays(-6))
                .Include(s => s.Parts).ThenInclude(p => p.Sections)
                .Include(s => s.Microcycle!).ThenInclude(m => m.Macrocycle)
                .AsSplitQuery()
                .AsNoTracking()
                .ToListAsync(ct);

            sessions = sessions.Where(s => DateOf(s) == today).ToList();

            var people = await PeopleAsync(sessions, ct);

            // Un atleta puede tener varias sesiones hoy: "Sesión 1 de 2", en orden de hora.
            var position = new Dictionary<Guid, (int Index, int Count)>();
            foreach (var g in sessions.GroupBy(s => s.Microcycle!.Macrocycle!.AthleteId))
            {
                var ordered = g.OrderBy(s => SessionTime.SortKey(s.ScheduledTime)).ThenBy(s => s.CreatedAt).ToList();
                for (var i = 0; i < ordered.Count; i++) position[ordered[i].TrainingSessionId] = (i + 1, ordered.Count);
            }

            var list = sessions
                .Select(s =>
                {
                    var dto = Fill(new LiveTrainingSummaryDto(), s, people, now);
                    (dto.DayIndex, dto.DayCount) = position.GetValueOrDefault(s.TrainingSessionId, (1, 1));
                    return dto;
                })
                .OrderBy(x => x.State switch { "en_proceso" => 0, "programada" => 1, _ => 2 })
                .ThenBy(x => x.State == "programada" ? SessionTime.SortKey(x.ScheduledTime) : "")
                .ThenByDescending(x => x.State == "programada" ? DateTime.MinValue : x.StartTime ?? DateTime.MinValue)
                .ThenBy(x => x.AthleteName)
                .ThenBy(x => x.DayIndex)
                .ToList();
            return ResponseContract<List<LiveTrainingSummaryDto>>.Ok(list);
        }

        // ══════════════════════════════════════════════════════════════
        // DETALLE
        // ══════════════════════════════════════════════════════════════

        public async Task<ResponseContract<LiveTrainingDto>> GetAsync(Guid coachId, Guid sessionId, TimeZoneInfo zone, CancellationToken ct = default)
        {
            var teams = await CoachTeamsAsync(coachId, ct);
            var s = await Visible(coachId, teams)
                .Where(x => x.TrainingSessionId == sessionId)
                .Include(x => x.Parts).ThenInclude(p => p.Sections)
                .Include(x => x.Microcycle!).ThenInclude(m => m.Macrocycle)
                .AsSplitQuery()
                .AsNoTracking()
                .FirstOrDefaultAsync(ct);
            if (s is null) return ResponseContract<LiveTrainingDto>.NotFound("La sesión no existe o no es de tus atletas.");

            var people = await PeopleAsync(new[] { s }, ct);
            var dto = Fill(new LiveTrainingDto(), s, people, DateTime.Now);
            dto.MacrocycleName = s.Microcycle?.Macrocycle?.Name;
            var siblings = (await context.TrainingSessions.AsNoTracking()
                    .Where(x => x.MicrocycleId == s.MicrocycleId && x.DayOfWeek == s.DayOfWeek && x.Status != "cancelada")
                    .Select(x => new { x.TrainingSessionId, x.ScheduledTime, x.CreatedAt })
                    .ToListAsync(ct))
                .OrderBy(x => SessionTime.SortKey(x.ScheduledTime)).ThenBy(x => x.CreatedAt)
                .Select(x => x.TrainingSessionId)
                .ToList();
            dto.DayIndex = Math.Max(1, siblings.IndexOf(s.TrainingSessionId) + 1);
            dto.DayCount = Math.Max(1, siblings.Count);
            dto.MicrocycleNumber = s.Microcycle?.Number ?? 0;
            dto.PhotosCount = new[] { s.PhotoEvidence1, s.PhotoEvidence2, s.PhotoEvidence3, s.PhotoEvidence4 }
                .Count(p => !string.IsNullOrWhiteSpace(p));
            dto.AthleteRpe = s.AthleteRpe;
            dto.AthleteSatisfaction = s.AthleteSatisfaction;
            dto.AthleteFeedback = s.AthleteFeedback;

            var (currentPart, currentSection) = Current(s);
            dto.Parts = Parts(s).Select(p => Part(p, s, currentPart, currentSection)).ToList();
            return ResponseContract<LiveTrainingDto>.Ok(dto);
        }

        // ══════════════════════════════════════════════════════════════
        // CALIFICACIÓN DEL ENTRENADOR
        // ══════════════════════════════════════════════════════════════

        public async Task<ResponseContract<LivePartDto>> RateAsync(Guid coachId, Guid partId, CoachPartRatingDto dto, CancellationToken ct = default)
        {
            if (dto.Rpe is < 0 or > 10)
                return ResponseContract<LivePartDto>.Invalid("El RPE observado va de 0 a 10.");
            if (dto.Score is < 1 or > 5)
                return ResponseContract<LivePartDto>.Invalid("La calidad de ejecución va de 1 a 5.");
            var note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim();
            if (note is { Length: > 500 })
                return ResponseContract<LivePartDto>.Invalid("La nota no puede superar 500 caracteres.");

            var teams = await CoachTeamsAsync(coachId, ct);
            var part = await context.SessionParts
                .Include(p => p.TrainingSession!).ThenInclude(s => s.Parts).ThenInclude(x => x.Sections)
                .Include(p => p.TrainingSession!).ThenInclude(s => s.Microcycle!).ThenInclude(m => m.Macrocycle)
                .AsSplitQuery()
                .FirstOrDefaultAsync(p => p.SessionPartId == partId &&
                                          (p.TrainingSession!.Microcycle!.Macrocycle!.CoachId == coachId ||
                                           teams.Contains(p.TrainingSession.Microcycle.Macrocycle.TeamId)), ct);
            if (part is null) return ResponseContract<LivePartDto>.NotFound("El bloque no existe o no es de tus atletas.");

            var session = part.TrainingSession!;
            if (!IsInProgress(session.Status) && !IsFinished(session.Status))
                return ResponseContract<LivePartDto>.Invalid("Podrás calificar el bloque cuando el atleta inicie la sesión.");

            var clear = dto.Rpe is null && dto.Score is null && note is null;
            part.CoachRpe = dto.Rpe;
            part.CoachScore = dto.Score;
            part.CoachNote = note;
            part.CoachRatedAt = clear ? null : DateTime.Now;
            part.CoachRatedById = clear ? null : coachId;
            await context.SaveChangesAsync(ct);

            var (cp, cs) = Current(session);
            return ResponseContract<LivePartDto>.Ok(Part(part, session, cp, cs),
                clear ? "Calificación borrada" : "Calificación guardada");
        }

        // ══════════════════════════════════════════════════════════════
        // COMPARACIÓN ATLETA VS. ENTRENADOR
        // ══════════════════════════════════════════════════════════════

        public async Task<ResponseContract<RatingComparisonDto>> ComparisonAsync(
            Guid coachId, Guid athleteId, DateTime? from, DateTime? to, CancellationToken ct = default)
        {
            var end = (to ?? DateTime.Now).Date.AddDays(1);
            var start = (from ?? end.AddDays(-90)).Date;
            if (start >= end) return ResponseContract<RatingComparisonDto>.Invalid("El rango de fechas no es válido.");
            if ((end - start).TotalDays > 400) return ResponseContract<RatingComparisonDto>.Invalid("El rango máximo es de un año.");

            var teams = await CoachTeamsAsync(coachId, ct);
            var sessions = await Visible(coachId, teams)
                .Where(s => s.Microcycle!.Macrocycle!.AthleteId == athleteId &&
                            s.StartTime != null && s.StartTime >= start && s.StartTime < end)
                .Include(s => s.Parts)
                .AsNoTracking()
                .ToListAsync(ct);

            var name = await context.Users.AsNoTracking()
                .Where(u => u.UserId == athleteId)
                .Select(u => (u.FirstName + " " + u.LastName).Trim())
                .FirstOrDefaultAsync(ct) ?? string.Empty;

            var rows = sessions
                .SelectMany(s => s.Parts.Where(p => p.QuizId == null).Select(p => (s, p)))
                .Where(x => (x.p.AthleteRpe != null || x.p.AthleteScore != null) && (x.p.CoachRpe != null || x.p.CoachScore != null))
                .ToList();

            var result = new RatingComparisonDto
            {
                AthleteId = athleteId,
                AthleteName = name,
                From = start,
                To = end.AddDays(-1),
                Sessions = rows.Select(x => x.s.TrainingSessionId).Distinct().Count(),
                Pairs = rows.Count,
                Overall = Agreement(rows.Select(x => x.p)),
                Components = rows
                    .GroupBy(x => ComponentKey(x.p.Name))
                    .Select(g => new ComponentComparisonDto
                    {
                        Component = g.First().p.Name.Trim(),
                        Blocks = g.Count(),
                        Agreement = Agreement(g.Select(x => x.p)),
                    })
                    .OrderByDescending(c => c.Blocks).ThenBy(c => c.Component)
                    .ToList(),
                SessionsDetail = rows
                    .GroupBy(x => x.s.TrainingSessionId)
                    .Select(g => new SessionComparisonDto
                    {
                        TrainingSessionId = g.Key,
                        Date = g.First().s.StartTime!.Value,
                        Parts = g.OrderBy(x => x.p.Order).Select(x => new PartComparisonDto
                        {
                            SessionPartId = x.p.SessionPartId,
                            Name = x.p.Name,
                            AthleteRpe = x.p.AthleteRpe,
                            CoachRpe = x.p.CoachRpe,
                            AthleteScore = x.p.AthleteScore,
                            CoachScore = x.p.CoachScore,
                            CoachNote = x.p.CoachNote,
                        }).ToList(),
                    })
                    .OrderByDescending(x => x.Date)
                    .Take(60)
                    .ToList(),
            };
            return ResponseContract<RatingComparisonDto>.Ok(result);
        }

        // ══════════════════════════════════════════════════════════════
        // HORA PROGRAMADA (varias sesiones el mismo día)
        // ══════════════════════════════════════════════════════════════

        public async Task<ResponseContract<SessionTimeDto>> SetTimeAsync(
            Guid coachId, Guid sessionId, SessionTimeDto dto, CancellationToken ct = default)
        {
            var time = SessionTime.Normalize(dto.Time);
            if (!string.IsNullOrWhiteSpace(dto.Time) && time == null)
                return ResponseContract<SessionTimeDto>.Invalid("La hora debe tener el formato HH:mm (por ejemplo 08:30).");
            var teams = await CoachTeamsAsync(coachId, ct);
            var session = await Visible(coachId, teams).FirstOrDefaultAsync(s => s.TrainingSessionId == sessionId, ct);
            if (session is null) return ResponseContract<SessionTimeDto>.NotFound("La sesión no existe o no es de tus atletas.");
            if (IsFinished(session.Status))
                return ResponseContract<SessionTimeDto>.Invalid("La sesión ya terminó.");
            session.ScheduledTime = time;
            session.UpdatedAt = DateTime.Now;
            await context.SaveChangesAsync(ct);
            return ResponseContract<SessionTimeDto>.Ok(new SessionTimeDto { Time = time },
                time == null ? "Hora borrada" : "Hora guardada");
        }

        // ══════════════════════════════════════════════════════════════
        // ACIERTOS CONTADOS POR EL ENTRENADOR
        // ══════════════════════════════════════════════════════════════

        public async Task<ResponseContract<LiveSectionDto>> SetCoachHitsAsync(
            Guid coachId, Guid sectionId, CoachHitsDto dto, CancellationToken ct = default)
        {
            var teams = await CoachTeamsAsync(coachId, ct);
            var section = await context.SessionSections
                .Include(x => x.SessionPart!).ThenInclude(p => p.TrainingSession!).ThenInclude(s => s.Microcycle!).ThenInclude(m => m.Macrocycle)
                .FirstOrDefaultAsync(x => x.SessionSectionId == sectionId &&
                                          (x.SessionPart!.TrainingSession!.Microcycle!.Macrocycle!.CoachId == coachId ||
                                           teams.Contains(x.SessionPart.TrainingSession.Microcycle.Macrocycle.TeamId)), ct);
            if (section is null) return ResponseContract<LiveSectionDto>.NotFound("La tanda no existe o no es de tus atletas.");
            var session = section.SessionPart!.TrainingSession!;
            if (!IsInProgress(session.Status) && !IsFinished(session.Status))
                return ResponseContract<LiveSectionDto>.Invalid("Podrás contar los aciertos cuando el atleta inicie la sesión.");
            if (dto.Hits is { } h && (h < 0 || h > section.NumberOfThrows))
                return ResponseContract<LiveSectionDto>.Invalid($"Los aciertos deben estar entre 0 y {section.NumberOfThrows}.");

            section.CoachHits = dto.Hits;
            section.CoachHitsAt = dto.Hits == null ? null : DateTime.Now;
            await context.SaveChangesAsync(ct);
            return ResponseContract<LiveSectionDto>.Ok(new LiveSectionDto
            {
                SessionSectionId = section.SessionSectionId,
                Name = section.Name,
                Throws = section.NumberOfThrows,
                Status = Norm(section.Status) is Done or Skipped ? Norm(section.Status) : "pendiente",
                Hits = section.Hits,
                CoachHits = section.CoachHits,
                StartTime = section.StartTime,
                EndTime = section.EndTime,
            }, dto.Hits == null ? "Aciertos borrados" : "Aciertos guardados");
        }

        public async Task<Guid?> AthleteForAsync(Guid coachId, Guid? sessionId, Guid? partId, Guid? sectionId, CancellationToken ct = default)
        {
            var teams = await CoachTeamsAsync(coachId, ct);
            var q = Visible(coachId, teams);
            if (sessionId is { } sid) q = q.Where(s => s.TrainingSessionId == sid);
            else if (partId is { } pid) q = q.Where(s => s.Parts.Any(p => p.SessionPartId == pid));
            else if (sectionId is { } xid) q = q.Where(s => s.Parts.Any(p => p.Sections.Any(x => x.SessionSectionId == xid)));
            else return null;
            return await q.Select(s => (Guid?)s.Microcycle!.Macrocycle!.AthleteId).FirstOrDefaultAsync(ct);
        }

        // ══════════════════════════════════════════════════════════════
        // INTENSIDAD ESPERADA Y CALIBRACIÓN
        // ══════════════════════════════════════════════════════════════

        public async Task<ResponseContract<PlannedRpeDto>> SetPlannedRpeAsync(
            Guid coachId, Guid sessionId, PlannedRpeDto dto, CancellationToken ct = default)
        {
            if (dto.Rpe is < 0 or > 10)
                return ResponseContract<PlannedRpeDto>.Invalid("La intensidad esperada va de 0 a 10.");
            var teams = await CoachTeamsAsync(coachId, ct);
            var session = await Visible(coachId, teams).FirstOrDefaultAsync(s => s.TrainingSessionId == sessionId, ct);
            if (session is null) return ResponseContract<PlannedRpeDto>.NotFound("La sesión no existe o no es de tus atletas.");
            // Se fija antes de que el atleta entrene: así no la influye lo que ya reportó.
            if (session.StartTime != null || IsInProgress(session.Status) || IsFinished(session.Status))
                return ResponseContract<PlannedRpeDto>.Invalid(
                    "La intensidad esperada se fija antes de que el atleta inicie la sesión.");
            session.PlannedRpe = dto.Rpe;
            session.PlannedRpeAt = dto.Rpe == null ? null : DateTime.Now;
            session.UpdatedAt = DateTime.Now;
            await context.SaveChangesAsync(ct);
            return ResponseContract<PlannedRpeDto>.Ok(new PlannedRpeDto { Rpe = session.PlannedRpe },
                dto.Rpe == null ? "Intensidad esperada borrada" : "Intensidad esperada guardada");
        }

        public async Task<ResponseContract<IntensityCalibrationDto>> CalibrationAsync(
            Guid coachId, Guid? athleteId, Guid? teamId, DateTime? from, DateTime? to, CancellationToken ct = default)
        {
            if (athleteId is null && teamId is null)
                return ResponseContract<IntensityCalibrationDto>.Invalid("Indica el atleta o el equipo.");
            var end = (to ?? DateTime.Now).Date.AddDays(1);
            var start = (from ?? end.AddDays(-180)).Date;
            if (start >= end) return ResponseContract<IntensityCalibrationDto>.Invalid("El rango de fechas no es válido.");
            if ((end - start).TotalDays > 400) return ResponseContract<IntensityCalibrationDto>.Invalid("El rango máximo es de un año.");

            var teams = await CoachTeamsAsync(coachId, ct);
            var query = Visible(coachId, teams)
                .Where(s => s.StartTime != null && s.StartTime >= start && s.StartTime < end && s.AthleteRpe != null);
            if (athleteId is { } a) query = query.Where(s => s.Microcycle!.Macrocycle!.AthleteId == a);
            if (teamId is { } t) query = query.Where(s => s.Microcycle!.Macrocycle!.TeamId == t);

            var rows = await query.AsNoTracking()
                .Select(s => new
                {
                    s.TrainingSessionId,
                    Date = s.StartTime!.Value,
                    s.PlannedRpe,
                    Athlete = s.AthleteRpe!.Value,
                    AthleteId = s.Microcycle!.Macrocycle!.AthleteId,
                    BlocksAvg = s.Parts.Where(p => p.AthleteRpe != null).Average(p => (double?)p.AthleteRpe),
                })
                .ToListAsync(ct);

            var ids = rows.Select(r => r.AthleteId).Append(athleteId ?? Guid.Empty).Distinct().ToList();
            var users = await context.Users.AsNoTracking()
                .Where(u => ids.Contains(u.UserId))
                .Select(u => new { u.UserId, u.FirstName, u.LastName, u.Image })
                .ToDictionaryAsync(u => u.UserId, ct);
            string NameOf(Guid id) => users.TryGetValue(id, out var u) ? $"{u.FirstName} {u.LastName}".Trim() : "Atleta";

            var name = athleteId is { } ai
                ? NameOf(ai)
                : await context.Teams.AsNoTracking().Where(x => x.TeamId == teamId).Select(x => x.NameTeam).FirstOrDefaultAsync(ct) ?? "Equipo";

            var paired = rows.Where(r => r.PlannedRpe != null).ToList();
            var pairs = paired.Select(r => (Coach: r.PlannedRpe!.Value, Athlete: r.Athlete)).ToList();
            var stats = Calibrate(pairs);

            var dto = new IntensityCalibrationDto
            {
                Scope = athleteId != null ? "athlete" : "team",
                AthleteId = athleteId,
                TeamId = teamId,
                Name = name,
                From = start,
                To = end.AddDays(-1),
                Pairs = pairs.Count,
                MissingPlanned = rows.Count - paired.Count,
                MeanPlanned = stats.MeanPlanned,
                MeanAthlete = stats.MeanAthlete,
                Bias = stats.Bias,
                Mae = stats.Mae,
                Agreement = stats.Agreement,
                Correlation = stats.Correlation,
                Slope = stats.Slope,
                Intercept = stats.Intercept,
                Pattern = stats.Pattern,
                Zones = stats.Zones,
                Points = paired
                    .OrderByDescending(r => r.Date)
                    .Take(200)
                    .Select(r => new IntensityPointDto
                    {
                        TrainingSessionId = r.TrainingSessionId,
                        Date = r.Date,
                        AthleteId = r.AthleteId,
                        AthleteName = NameOf(r.AthleteId),
                        Planned = r.PlannedRpe!.Value,
                        Athlete = r.Athlete,
                        BlocksAvg = r.BlocksAvg is { } b ? Math.Round(b, 1) : null,
                    })
                    .ToList(),
            };

            if (pairs.Count >= 5)
            {
                for (var p = 0; p <= 10; p++)
                {
                    var v = stats.Slope is { } sl && stats.Intercept is { } ic
                        ? ic + sl * p
                        : p + (stats.Bias ?? 0);
                    dto.Expected.Add(new ExpectedRpeDto { Planned = p, Athlete = Math.Round(Math.Clamp(v, 0, 10), 1) });
                }
            }

            if (athleteId is null)
            {
                dto.Athletes = paired
                    .GroupBy(r => r.AthleteId)
                    .Select(g =>
                    {
                        var st = Calibrate(g.Select(r => (r.PlannedRpe!.Value, r.Athlete)).ToList());
                        return new AthleteCalibrationDto
                        {
                            AthleteId = g.Key,
                            Name = NameOf(g.Key),
                            Image = users.TryGetValue(g.Key, out var u) ? u.Image : null,
                            Pairs = g.Count(),
                            Bias = st.Bias,
                            Mae = st.Mae,
                            Agreement = st.Agreement,
                            Slope = st.Slope,
                            Pattern = st.Pattern,
                        };
                    })
                    .OrderByDescending(x => x.Mae ?? 0)
                    .ToList();
            }
            return ResponseContract<IntensityCalibrationDto>.Ok(dto);
        }

        private sealed record CalibrationStats(
            double? MeanPlanned, double? MeanAthlete, double? Bias, double? Mae, double? Agreement,
            double? Correlation, double? Slope, double? Intercept, string Pattern, List<IntensityZoneDto> Zones);

        /// <summary>ES: Sesgo, error, acuerdo, recta de regresión, zonas (baja/media/alta) y patrón.</summary>
        private static CalibrationStats Calibrate(List<(int Coach, int Athlete)> pairs)
        {
            static double R(double v, int d = 1) => Math.Round(v, d);
            var zones = new List<IntensityZoneDto>();
            foreach (var (key, label, min, max) in new[] { ("baja", "Baja (0-3)", 0, 3), ("media", "Media (4-6)", 4, 6), ("alta", "Alta (7-10)", 7, 10) })
            {
                var z = pairs.Where(p => p.Coach >= min && p.Coach <= max).ToList();
                zones.Add(new IntensityZoneDto
                {
                    Zone = key,
                    Label = label,
                    Sessions = z.Count,
                    CoachAvg = z.Count == 0 ? null : R(z.Average(p => p.Coach)),
                    AthleteAvg = z.Count == 0 ? null : R(z.Average(p => p.Athlete)),
                    Gap = z.Count == 0 ? null : R(z.Average(p => p.Athlete - p.Coach)),
                    HarderPct = z.Count == 0 ? null : R(z.Count(p => p.Athlete - p.Coach > 1) * 100.0 / z.Count, 0),
                    EasierPct = z.Count == 0 ? null : R(z.Count(p => p.Coach - p.Athlete > 1) * 100.0 / z.Count, 0),
                });
            }
            if (pairs.Count == 0)
                return new CalibrationStats(null, null, null, null, null, null, null, null, "insuficiente", zones);

            var n = pairs.Count;
            var mc = pairs.Average(p => p.Coach);
            var ma = pairs.Average(p => p.Athlete);
            var bias = pairs.Average(p => p.Athlete - p.Coach);
            var mae = pairs.Average(p => Math.Abs(p.Athlete - p.Coach));
            var agreement = pairs.Count(p => Math.Abs(p.Athlete - p.Coach) <= 1) * 100.0 / n;
            var sxx = pairs.Sum(p => (p.Coach - mc) * (p.Coach - mc));
            var syy = pairs.Sum(p => (p.Athlete - ma) * (p.Athlete - ma));
            var sxy = pairs.Sum(p => (p.Coach - mc) * (p.Athlete - ma));
            double? slope = sxx > 0 ? sxy / sxx : null;
            double? intercept = slope is { } s ? ma - s * mc : null;
            double? corr = sxx > 0 && syy > 0 ? sxy / Math.Sqrt(sxx * syy) : null;

            var low = zones[0];
            var high = zones[2];
            string pattern;
            if (n < 5) pattern = "insuficiente";
            else if (mae <= 1.0 && Math.Abs(bias) < 1) pattern = "calibrado";
            else if (slope is < 0.6 &&
                     ((low.Sessions > 0 && low.Gap >= 1 && high.Sessions > 0 && high.Gap <= -1) ||
                      (low.Sessions > 0 && low.Gap >= 1.5) || (high.Sessions > 0 && high.Gap <= -1.5)))
                pattern = "compresion";
            else if (bias >= 1.5) pattern = "subestima";
            else if (bias <= -1.5) pattern = "sobreestima";
            else pattern = "variable";

            return new CalibrationStats(R(mc), R(ma), R(bias), R(mae), R(agreement, 0),
                corr is { } c ? R(c, 2) : null, slope is { } sl ? R(sl, 2) : null, intercept is { } ic ? R(ic, 2) : null,
                pattern, zones);
        }

        private static string ComponentKey(string? name) => Norm(name).Replace("+", "").Replace(" ", "");

        private static RatingAgreementDto Agreement(IEnumerable<SessionPart> parts)
        {
            var list = parts.ToList();
            var rpe = list.Where(p => p.AthleteRpe != null && p.CoachRpe != null).ToList();
            var score = list.Where(p => p.AthleteScore != null && p.CoachScore != null).ToList();
            double? Avg(IEnumerable<int> v) { var a = v.ToList(); return a.Count == 0 ? null : Math.Round(a.Average(), 1); }
            return new RatingAgreementDto
            {
                RpePairs = rpe.Count,
                ScorePairs = score.Count,
                AthleteRpe = Avg(rpe.Select(p => p.AthleteRpe!.Value)),
                CoachRpe = Avg(rpe.Select(p => p.CoachRpe!.Value)),
                RpeGap = Avg(rpe.Select(p => p.AthleteRpe!.Value - p.CoachRpe!.Value)),
                RpeAgreement = rpe.Count == 0 ? null
                    : Math.Round(rpe.Count(p => Math.Abs(p.AthleteRpe!.Value - p.CoachRpe!.Value) <= 1) * 100.0 / rpe.Count, 0),
                AthleteScore = Avg(score.Select(p => p.AthleteScore!.Value)),
                CoachScore = Avg(score.Select(p => p.CoachScore!.Value)),
                ScoreGap = Avg(score.Select(p => p.AthleteScore!.Value - p.CoachScore!.Value)),
                ScoreAgreement = score.Count == 0 ? null
                    : Math.Round(score.Count(p => p.AthleteScore == p.CoachScore) * 100.0 / score.Count, 0),
            };
        }

        // ══════════════════════════════════════════════════════════════
        // UTILIDADES
        // ══════════════════════════════════════════════════════════════

        /// <summary>ES: Equipos que entrena (como dueño o como entrenador miembro). En caché 60 s.</summary>
        private async Task<List<Guid>> CoachTeamsAsync(Guid coachId, CancellationToken ct)
        {
            var key = $"live:coach-teams:{coachId}";
            if (cache.TryGetValue(key, out List<Guid>? cached) && cached != null) return cached;
            var teams = await context.Teams.AsNoTracking()
                .Where(t => t.CoachId == coachId ||
                            context.TeamsUsers.Any(c => c.TeamId == t.TeamId && c.UserId == coachId && c.Status &&
                                                        c.User!.UserRoles!.Any(ur => ur.RolId == RoleIds.Coach)))
                .Select(t => t.TeamId)
                .ToListAsync(ct);
            cache.Set(key, teams, TeamsCacheTtl);
            return teams;
        }

        private IQueryable<TrainingSession> Visible(Guid coachId, List<Guid> teams) =>
            context.TrainingSessions.Where(s => s.Microcycle!.Macrocycle!.CoachId == coachId ||
                                                teams.Contains(s.Microcycle.Macrocycle.TeamId));

        private sealed record Person(string Name, string? Image);

        private async Task<(Dictionary<Guid, Person> Users, Dictionary<Guid, string?> Teams)> PeopleAsync(
            IEnumerable<TrainingSession> sessions, CancellationToken ct)
        {
            var list = sessions.ToList();
            var userIds = list.Select(s => s.Microcycle!.Macrocycle!.AthleteId).Distinct().ToList();
            var teamIds = list.Select(s => s.Microcycle!.Macrocycle!.TeamId).Distinct().ToList();
            var users = await context.Users.AsNoTracking()
                .Where(u => userIds.Contains(u.UserId))
                .Select(u => new { u.UserId, u.FirstName, u.LastName, u.Image })
                .ToListAsync(ct);
            var teams = await context.Teams.AsNoTracking()
                .Where(t => teamIds.Contains(t.TeamId))
                .Select(t => new { t.TeamId, t.NameTeam })
                .ToListAsync(ct);
            return (users.ToDictionary(u => u.UserId, u => new Person($"{u.FirstName} {u.LastName}".Trim(), u.Image)),
                    teams.ToDictionary(t => t.TeamId, t => t.NameTeam));
        }

        private static IEnumerable<SessionPart> Parts(TrainingSession s) => s.Parts.OrderBy(p => p.Order);

        private static IEnumerable<SessionSection> Sections(SessionPart p) =>
            p.Sections.OrderBy(x => x.CreatedAt).ThenBy(x => x.Name);

        private static bool IsPending(SessionSection x) => Norm(x.Status) is not (Done or Skipped);

        /// <summary>ES: Bloque y ejercicio en curso: el primer ejercicio pendiente, en orden.</summary>
        private static (Guid? Part, Guid? Section) Current(TrainingSession s)
        {
            if (!IsInProgress(s.Status)) return (null, null);
            foreach (var p in Parts(s))
                foreach (var x in Sections(p))
                    if (IsPending(x)) return (p.SessionPartId, x.SessionSectionId);
            return (null, null);
        }

        private static T Fill<T>(T dto, TrainingSession s, (Dictionary<Guid, Person> Users, Dictionary<Guid, string?> Teams) people, DateTime now)
            where T : LiveTrainingSummaryDto
        {
            var macro = s.Microcycle!.Macrocycle!;
            var person = people.Users.GetValueOrDefault(macro.AthleteId);
            var sections = s.Parts.SelectMany(p => p.Sections).ToList();
            var done = sections.Where(x => Norm(x.Status) == Done).ToList();
            var withHits = done.Where(x => x.Hits != null).ToList();
            var state = IsInProgress(s.Status) ? "en_proceso" : IsFinished(s.Status) ? "finalizada" : "programada";

            var marks = sections.Select(x => x.EndTime)
                .Concat(s.Parts.Select(p => p.RpeAt))
                .Append(s.StartTime)
                .Where(d => d != null)
                .Select(d => d!.Value)
                .ToList();
            DateTime? last = marks.Count == 0 ? null : marks.Max();

            var (cp, cs) = Current(s);
            var currentPart = cp == null ? null : s.Parts.First(p => p.SessionPartId == cp);
            var ratedParts = s.Parts.Where(p => p.QuizId == null).ToList();

            dto.TrainingSessionId = s.TrainingSessionId;
            dto.AthleteId = macro.AthleteId;
            dto.AthleteName = string.IsNullOrWhiteSpace(person?.Name) ? "Atleta" : person!.Name;
            dto.AthleteImage = person?.Image;
            dto.TeamId = macro.TeamId;
            dto.TeamName = people.Teams.GetValueOrDefault(macro.TeamId);
            dto.DayOfWeek = s.DayOfWeek;
            dto.Date = DateOf(s);
            dto.ScheduledTime = SessionTime.Normalize(s.ScheduledTime);
            dto.State = state;
            dto.PlannedMinutes = s.Duration;
            dto.StartTime = s.StartTime;
            dto.EndTime = s.EndTime;
            dto.ServerTime = now;
            dto.ElapsedSeconds = s.StartTime is null ? 0
                : state == "finalizada" && s.EndTime.HasValue ? Math.Max(0, (int)(s.EndTime.Value - s.StartTime.Value).TotalSeconds)
                : state == "en_proceso" ? Math.Max(0, (int)(now - s.StartTime.Value).TotalSeconds) : 0;
            dto.LastActivityAt = last;
            dto.Idle = state == "en_proceso" && last != null && now - last.Value > IdleAfter;
            dto.StartFatigueRpe = s.StartFatigueRpe;
            dto.PlannedRpe = s.PlannedRpe;
            dto.SessionRpe = s.AthleteRpe;
            dto.SectionsTotal = sections.Count;
            dto.SectionsDone = done.Count;
            dto.SectionsSkipped = sections.Count(x => Norm(x.Status) == Skipped);
            dto.ThrowsPlanned = sections.Sum(x => x.NumberOfThrows);
            dto.ThrowsDone = done.Sum(x => x.NumberOfThrows);
            dto.Hits = withHits.Sum(x => x.Hits!.Value);
            dto.HitsThrows = withHits.Sum(x => x.NumberOfThrows);
            dto.Effectiveness = dto.HitsThrows > 0 ? Math.Round(dto.Hits * 100.0 / dto.HitsThrows, 1) : null;
            var coachHits = sections.Where(x => x.CoachHits != null).ToList();
            dto.CoachHits = coachHits.Sum(x => x.CoachHits!.Value);
            dto.CoachHitsThrows = coachHits.Sum(x => x.NumberOfThrows);
            dto.StartedByCoach = s.StartedByCoachId != null;
            dto.PartsTotal = s.Parts.Count;
            dto.PartsDone = s.Parts.Count(p => p.Sections.Count > 0 && p.Sections.All(x => !IsPending(x)));
            dto.PartsRated = ratedParts.Count(p => p.CoachRpe != null || p.CoachScore != null);
            dto.CurrentPart = currentPart?.Name;
            dto.CurrentSection = cs == null ? null : currentPart?.Sections.First(x => x.SessionSectionId == cs).Name;
            dto.LastPartRpe = s.Parts.Where(p => p.AthleteRpe != null && p.RpeAt != null)
                .OrderByDescending(p => p.RpeAt).Select(p => p.AthleteRpe).FirstOrDefault();
            return dto;
        }

        private static LivePartDto Part(SessionPart p, TrainingSession s, Guid? currentPart, Guid? currentSection)
        {
            var sections = Sections(p).ToList();
            var done = sections.Where(x => Norm(x.Status) == Done).ToList();
            var withHits = done.Where(x => x.Hits != null).ToList();
            var state = sections.Count > 0 && sections.All(x => !IsPending(x)) ? "terminado"
                : p.SessionPartId == currentPart ? "en_curso"
                : sections.Any(x => !IsPending(x)) ? "en_curso"
                : "pendiente";
            return new LivePartDto
            {
                SessionPartId = p.SessionPartId,
                Name = p.Name,
                Order = p.Order,
                IsTheory = p.QuizId != null,
                State = state,
                DurationSeconds = sections
                    .Where(x => x.StartTime != null && x.EndTime != null)
                    .Sum(x => Math.Max(0, (int)(x.EndTime!.Value - x.StartTime!.Value).TotalSeconds)),
                ThrowsPlanned = sections.Sum(x => x.NumberOfThrows),
                ThrowsDone = done.Sum(x => x.NumberOfThrows),
                Hits = withHits.Sum(x => x.Hits!.Value),
                HitsThrows = withHits.Sum(x => x.NumberOfThrows),
                CoachHits = sections.Where(x => x.CoachHits != null).Sum(x => x.CoachHits!.Value),
                CoachHitsThrows = sections.Where(x => x.CoachHits != null).Sum(x => x.NumberOfThrows),
                Sections = sections.Select(x => new LiveSectionDto
                {
                    SessionSectionId = x.SessionSectionId,
                    Name = x.Name,
                    Throws = x.NumberOfThrows,
                    Status = Norm(x.Status) is Done or Skipped ? Norm(x.Status) : "pendiente",
                    Hits = x.Hits,
                    CoachHits = x.CoachHits,
                    StartTime = x.StartTime,
                    EndTime = x.EndTime,
                    Seconds = x.StartTime != null && x.EndTime != null
                        ? Math.Max(0, (int)(x.EndTime.Value - x.StartTime.Value).TotalSeconds) : 0,
                    Current = x.SessionSectionId == currentSection,
                }).ToList(),
                AthleteRpe = p.AthleteRpe,
                AthleteScore = p.AthleteScore,
                PhotoUrl = p.PhotoEvidence,
                AthleteAt = p.RpeAt,
                CoachRpe = p.CoachRpe,
                CoachScore = p.CoachScore,
                CoachNote = p.CoachNote,
                CoachRatedAt = p.CoachRatedAt,
            };
        }

        private DateTime Today(TimeZoneInfo zone) => TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), zone).Date;

        private static DateTime DateOf(TrainingSession s) => s.Microcycle!.StartDate.Date.AddDays(DayOffset(s.DayOfWeek));

        private static int DayOffset(string? day) => Norm(day) switch
        {
            "lunes" => 0,
            "martes" => 1,
            "miercoles" or "miércoles" => 2,
            "jueves" => 3,
            "viernes" => 4,
            "sabado" or "sábado" => 5,
            "domingo" => 6,
            _ => 0,
        };
    }
}
