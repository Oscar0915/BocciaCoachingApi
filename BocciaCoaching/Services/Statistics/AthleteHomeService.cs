using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Statistic;
using BocciaCoaching.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Statistics
{
    public interface IAthleteHomeService
    {
        /// <summary>ES: Resumen personal del atleta (su semana, su mes, bienestar, pruebas y próximo evento).</summary>
        Task<ResponseContract<AthleteHomeSummaryDto>> GetAsync(Guid athleteId, DateTime today, CancellationToken ct = default);
    }

    public sealed class AthleteHomeService(ApplicationDbContext context, ILogger<AthleteHomeService> logger) : IAthleteHomeService
    {
        private const int SaremasMaxPerThrow = 5;

        private sealed record Session(Guid Id, DateTime Date, string Status, int Duration, int? Rpe, int? PlannedRpe,
            DateTime? Start, DateTime? End, int PausedSeconds)
        {
            public bool Done => Status is "terminada" or "finalizada";
            public bool Cancelled => Status == "cancelada";
            public double Minutes => Start.HasValue && End.HasValue && End > Start
                ? Math.Max(0, (End.Value - Start.Value).TotalMinutes - PausedSeconds / 60.0)
                : Duration;
        }

        public async Task<ResponseContract<AthleteHomeSummaryDto>> GetAsync(Guid athleteId, DateTime today, CancellationToken ct = default)
        {
            try
            {
                today = today.Date;
                var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
                var monthStart = new DateTime(today.Year, today.Month, 1);
                var from = monday < monthStart ? monday : monthStart;
                var weekEnd = monday.AddDays(7);
                var monthEnd = monthStart.AddMonths(1);
                var to = weekEnd > monthEnd ? weekEnd : monthEnd;

                var raw = await context.TrainingSessions.AsNoTracking()
                    .Where(s => s.Microcycle != null && s.Microcycle.Macrocycle != null && s.Microcycle.Macrocycle.AthleteId == athleteId &&
                                s.Microcycle.EndDate >= from && s.Microcycle.StartDate < to)
                    .Select(s => new
                    {
                        s.TrainingSessionId, s.DayOfWeek, s.Status, s.Duration, s.AthleteRpe, s.PlannedRpe, s.StartTime, s.EndTime,
                        s.PausedSeconds, s.ScheduledTime,
                        MicroStart = s.Microcycle!.StartDate, s.Microcycle.Number, s.Microcycle.Type, s.Microcycle.PeriodName,
                        MacroName = s.Microcycle.Macrocycle!.Name,
                        Parts = s.Parts.Count,
                        Throws = s.Parts.SelectMany(p => p.Sections).Sum(x => (int?)x.NumberOfThrows) ?? 0,
                    })
                    .ToListAsync(ct);
                var sessions = raw
                    .Select(s => (Info: s, S: new Session(s.TrainingSessionId, s.MicroStart.Date.AddDays(DayOffset(s.DayOfWeek)),
                        (s.Status ?? "").Trim().ToLowerInvariant(), s.Duration, s.AthleteRpe, s.PlannedRpe, s.StartTime, s.EndTime, s.PausedSeconds)))
                    .Where(x => !x.S.Cancelled)
                    .ToList();

                var dto = new AthleteHomeSummaryDto { Today = today };

                dto.TodaySessions = sessions.Where(x => x.S.Date == today)
                    .OrderBy(x => x.Info.ScheduledTime ?? "99")
                    .Select(x => new AthleteHomeSessionDto
                    {
                        TrainingSessionId = x.S.Id,
                        MacrocycleName = x.Info.MacroName,
                        MicrocycleNumber = x.Info.Number,
                        MicrocycleType = x.Info.Type,
                        PeriodName = x.Info.PeriodName,
                        Duration = x.S.Duration,
                        Status = x.S.Status,
                        ScheduledTime = x.Info.ScheduledTime,
                        Parts = x.Info.Parts,
                        Throws = x.Info.Throws,
                    })
                    .ToList();

                // ── Semana (lunes a domingo) ──
                for (var d = monday; d < weekEnd; d = d.AddDays(1))
                {
                    var day = sessions.Where(x => x.S.Date == d).Select(x => x.S).ToList();
                    var done = day.Count(s => s.Done);
                    var status = day.Count == 0 ? "rest"
                        : done == day.Count ? "done"
                        : d >= today ? "pending"
                        : done > 0 ? "partial" : "missed";
                    dto.Week.Add(new AthleteHomeDayDto { Date = d, Status = status, Sessions = day.Count, Done = done });
                }
                var weekDone = sessions.Select(x => x.S).Where(s => s.Date >= monday && s.Date < weekEnd && s.Done).ToList();
                var loads = weekDone.Where(s => s.Rpe.HasValue).Select(s => s.Rpe!.Value * s.Minutes).ToList();
                dto.WeekLoad = loads.Count == 0 ? null : Math.Round(loads.Sum());
                dto.WeekRpe = weekDone.Any(s => s.Rpe.HasValue) ? Math.Round(weekDone.Where(s => s.Rpe.HasValue).Average(s => s.Rpe!.Value), 1) : null;
                dto.WeekPlannedRpe = weekDone.Any(s => s.PlannedRpe.HasValue) ? Math.Round(weekDone.Where(s => s.PlannedRpe.HasValue).Average(s => s.PlannedRpe!.Value), 1) : null;

                // ── Mes: vencidas = ya pasaron o se hicieron ──
                var month = sessions.Select(x => x.S).Where(s => s.Date >= monthStart && s.Date < monthEnd && (s.Done || s.Date < today)).ToList();
                dto.MonthDue = month.Count;
                dto.MonthDone = month.Count(s => s.Done);
                dto.MonthCompliance = month.Count == 0 ? null : Math.Round(dto.MonthDone * 100.0 / month.Count, 1);

                // ── Bienestar: 180 días (90 del período más largo y 90 anteriores para comparar) ──
                var since = today.AddDays(-179);
                dto.Wellness = (await context.DailyWellnessAssessments.AsNoTracking()
                        .Where(w => w.AthleteId == athleteId && w.AssessmentDate >= since && w.AssessmentDate < today.AddDays(1) &&
                                    w.ScaleVersion == DailyWellness.McLeanScaleVersion)
                        .Select(w => new { w.AssessmentDate, w.AverageScore, w.ReadinessLevel, w.Sleep, w.Fatigue, w.MusclePain, w.Stress, w.Mood })
                        .ToListAsync(ct))
                    .GroupBy(w => w.AssessmentDate.Date)
                    .Select(g => g.OrderByDescending(w => w.AssessmentDate).First())
                    .OrderBy(w => w.AssessmentDate)
                    .Select(w => new AthleteHomeWellnessDto
                    {
                        Date = w.AssessmentDate.Date, Score = Math.Round(w.AverageScore, 2), Level = w.ReadinessLevel,
                        Sleep = w.Sleep, Fatigue = w.Fatigue, MusclePain = w.MusclePain, Stress = w.Stress, Mood = w.Mood,
                    })
                    .ToList();
                var last14 = dto.Wellness.Where(w => w.Date >= today.AddDays(-13)).ToList();
                dto.WellnessAverage = last14.Count == 0 ? null : Math.Round(last14.Average(w => w.Score), 2);

                // ── Pruebas (último año) ──
                var year = today.AddYears(-1);
                var strength = await context.StrengthStatistics.AsNoTracking()
                    .Where(s => s.AthleteId == athleteId && s.AssessStrength != null && s.AssessStrength.State == "T" && s.AssessStrength.EvaluationDate >= year)
                    .Select(s => new AthleteHomePointDto { Date = s.AssessStrength!.EvaluationDate, Value = s.EffectivenessPercentage })
                    .ToListAsync(ct);
                var direction = await context.DirectionStatistics.AsNoTracking()
                    .Where(s => s.AthleteId == athleteId && s.AssessDirection != null && s.AssessDirection.State == "T" && s.AssessDirection.EvaluationDate >= year)
                    .Select(s => new AthleteHomePointDto { Date = s.AssessDirection!.EvaluationDate, Value = s.EffectivenessPercentage })
                    .ToListAsync(ct);
                var saremasRaw = await context.SaremasThrows.AsNoTracking()
                    .Where(t => t.AthleteId == athleteId && t.Status && t.SaremasEvaluation != null &&
                                t.SaremasEvaluation.State == "Completed" && t.SaremasEvaluation.EvaluationDate >= year)
                    .GroupBy(t => new { t.SaremasEvalId, t.SaremasEvaluation!.EvaluationDate })
                    .Select(g => new { g.Key.EvaluationDate, Sum = g.Sum(t => t.ScoreValue ?? t.ScoreObtained), Count = g.Count() })
                    .ToListAsync(ct);
                var saremas = saremasRaw.Where(r => r.Count > 0)
                    .Select(r => new AthleteHomePointDto { Date = r.EvaluationDate, Value = r.Sum * 100.0 / (r.Count * SaremasMaxPerThrow) })
                    .ToList();

                AthleteHomeTestDto Test(string key, string label, List<AthleteHomePointDto> points)
                {
                    var ordered = points
                        .Select(p => new AthleteHomePointDto { Date = p.Date.Date, Value = Math.Round(p.Value, 1) })
                        .OrderBy(p => p.Date)
                        .ToList();
                    return new AthleteHomeTestDto
                    {
                        Key = key,
                        Label = label,
                        Points = ordered,
                        Last = ordered.Count > 0 ? ordered[^1].Value : null,
                        Previous = ordered.Count > 1 ? ordered[^2].Value : null,
                        LastDate = ordered.Count > 0 ? ordered[^1].Date : null,
                    };
                }
                dto.Tests = new List<AthleteHomeTestDto>
                {
                    Test("fuerza", "Fuerza", strength),
                    Test("direccion", "Dirección", direction),
                    Test("saremas", "SAREMAS+", saremas),
                };

                // ── Próximo evento de sus macrociclos ──
                var next = await context.MacrocycleEvents.AsNoTracking()
                    .Where(e => e.Macrocycle != null && e.Macrocycle.AthleteId == athleteId && e.EndDate >= today)
                    .OrderBy(e => e.StartDate)
                    .Select(e => new { e.Name, e.Type, e.StartDate, e.Location })
                    .FirstOrDefaultAsync(ct);
                if (next != null)
                {
                    dto.NextEvent = new AthleteHomeEventDto
                    {
                        Name = next.Name,
                        Type = next.Type,
                        StartDate = next.StartDate,
                        Location = next.Location,
                        DaysLeft = Math.Max(0, (int)(next.StartDate.Date - today).TotalDays),
                    };
                }

                return ResponseContract<AthleteHomeSummaryDto>.Ok(dto);
            }
            catch (Exception e)
            {
                logger.LogError(e, "Error al armar el resumen del atleta {AthleteId}", athleteId);
                return ResponseContract<AthleteHomeSummaryDto>.Fail("No se pudo cargar tu resumen.");
            }
        }

        private static int DayOffset(string? day) => (day ?? "").Trim().ToLowerInvariant() switch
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
