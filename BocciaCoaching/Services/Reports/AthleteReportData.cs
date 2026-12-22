using BocciaCoaching.Data;
using BocciaCoaching.Services.Sharing;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Reports
{
    /// <summary>ES: Todo lo que el PDF puede mostrar; cada componente usa su parte.</summary>
    public sealed class AthleteReportData
    {
        public string AthleteName { get; set; } = string.Empty;
        public string? Category { get; set; }
        public string? Email { get; set; }
        public int? Age { get; set; }
        public List<string> Teams { get; set; } = new();
        public List<string> Coaches { get; set; } = new();
        public DateTime From { get; set; }
        public DateTime To { get; set; }
        public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;

        /// <summary>ES: Evaluaciones del periodo, la más reciente primero (Kind: strength|direction|saremas).</summary>
        public List<ShareEvaluationDto> Evaluations { get; set; } = new();

        public int SessionsCompleted { get; set; }
        public int SessionsScheduled { get; set; }
        public int SessionsCancelled { get; set; }

        public int WellnessCount { get; set; }
        public double? WellnessSleep { get; set; }
        public double? WellnessStress { get; set; }
        public double? WellnessFatigue { get; set; }
        public double? WellnessMusclePain { get; set; }
        public double? WellnessMood { get; set; }

        public List<(string Tournament, DateTime Date, string Medal, int? Position, string? Location)> Achievements { get; set; } = new();

        public IEnumerable<ShareEvaluationDto> OfKind(string kind) => Evaluations.Where(e => e.Kind == kind);
    }

    public interface IAthleteReportDataService
    {
        Task<AthleteReportData?> LoadAsync(Guid athleteId, DateTime from, DateTime to, CancellationToken ct = default);
    }

    public sealed class AthleteReportDataService(ApplicationDbContext context) : IAthleteReportDataService
    {
        public async Task<AthleteReportData?> LoadAsync(Guid athleteId, DateTime from, DateTime to, CancellationToken ct = default)
        {
            var user = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == athleteId, ct);
            if (user == null) return null;

            var data = new AthleteReportData
            {
                AthleteName = $"{user.FirstName} {user.LastName}".Trim(),
                Category = user.Category,
                Email = user.Email,
                Age = user.BirthDate is { } b ? (int)((DateTime.UtcNow - b).TotalDays / 365.25) : null,
                From = from.Date,
                To = to.Date,
            };

            // Equipos activos y sus entrenadores.
            var teams = await context.TeamsUsers.AsNoTracking()
                .Where(tu => tu.UserId == athleteId && tu.Status && tu.Team!.Status != false)
                .Select(tu => new
                {
                    Name = tu.Team!.NameTeam,
                    Coach = context.Users.Where(u => u.UserId == tu.Team.CoachId)
                        .Select(u => (u.FirstName + " " + u.LastName).Trim()).FirstOrDefault(),
                })
                .ToListAsync(ct);
            data.Teams = teams.Select(t => t.Name ?? "—").Distinct().ToList();
            data.Coaches = teams.Select(t => t.Coach).Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c!).Distinct().ToList();

            // Evaluaciones (fuerza, dirección y SAREMAS) dentro del periodo.
            var toExclusive = to.Date.AddDays(1);
            data.Evaluations = (await AthleteEvaluations.ListAsync(context, athleteId, null, null, ct))
                .Where(e => e.Date >= from.Date && e.Date < toExclusive)
                .ToList();

            // Sesiones del periodo (por la fecha real: inicio de la semana + día).
            var sessions = await context.TrainingSessions.AsNoTracking()
                .Where(s => s.Microcycle!.Macrocycle!.AthleteId == athleteId &&
                            s.Microcycle.StartDate < toExclusive && s.Microcycle.EndDate >= from.Date.AddDays(-7))
                .Select(s => new { s.Status, s.DayOfWeek, s.Microcycle!.StartDate })
                .ToListAsync(ct);
            foreach (var s in sessions)
            {
                var date = Training.SessionScheduleService.SessionDate(s.StartDate, s.DayOfWeek);
                if (date < from.Date || date >= toExclusive) continue;
                var status = (s.Status ?? "").Trim().ToLowerInvariant();
                if (status is "completada" or "finalizada") data.SessionsCompleted++;
                else if (status is "cancelada") data.SessionsCancelled++;
                else data.SessionsScheduled++;
            }

            // Bienestar del periodo (McLean 1-5; 5 = mejor).
            var wellness = await context.DailyWellnessAssessments.AsNoTracking()
                .Where(w => w.AthleteId == athleteId && w.AssessmentDate >= from.Date && w.AssessmentDate < toExclusive)
                .Select(w => new { w.Sleep, w.Stress, w.Fatigue, w.MusclePain, w.Mood })
                .ToListAsync(ct);
            data.WellnessCount = wellness.Count;
            if (wellness.Count > 0)
            {
                data.WellnessSleep = wellness.Average(w => w.Sleep);
                data.WellnessStress = wellness.Average(w => w.Stress);
                data.WellnessFatigue = wellness.Average(w => w.Fatigue);
                data.WellnessMusclePain = wellness.Average(w => w.MusclePain);
                data.WellnessMood = wellness.Average(w => w.Mood);
            }

            // Logros del periodo.
            data.Achievements = (await context.AthleteAchievements.AsNoTracking()
                    .Where(a => a.AthleteId == athleteId && a.EventDate >= from.Date && a.EventDate < toExclusive)
                    .OrderByDescending(a => a.EventDate)
                    .ToListAsync(ct))
                .Select(a => (a.Tournament, a.EventDate, a.Medal, a.Position, a.Location))
                .ToList();

            return data;
        }

        /// <summary>ES: Datos inventados para la vista previa de la plantilla en el back office.</summary>
        public static AthleteReportData Sample()
        {
            var today = DateTime.UtcNow.Date;
            ShareEvaluationDto Eval(string kind, int daysAgo, int throws, int points) => new()
            {
                Kind = kind,
                Id = Guid.NewGuid(),
                TeamId = Guid.Empty,
                Date = today.AddDays(-daysAgo),
                TeamName = "Selección BC3",
                Description = kind switch { "strength" => "Fuerza semanal", "direction" => "Dirección", _ => "SAREMAS+ estándar" },
                Throws = throws,
                Points = points,
                Percent = Math.Round(points * 100.0 / (throws * 5), 1),
            };
            return new AthleteReportData
            {
                AthleteName = "Nicol Ruiz (ejemplo)",
                Category = "BC3",
                Email = "nicol@ejemplo.com",
                Age = 19,
                Teams = new() { "Selección BC3" },
                Coaches = new() { "Carlos Pérez" },
                From = today.AddDays(-90),
                To = today,
                Evaluations = new()
                {
                    Eval("saremas", 3, 28, 103),
                    Eval("strength", 10, 24, 86),
                    Eval("direction", 17, 24, 78),
                    Eval("saremas", 31, 28, 92),
                    Eval("strength", 45, 24, 74),
                },
                SessionsCompleted = 18,
                SessionsScheduled = 3,
                SessionsCancelled = 1,
                WellnessCount = 54,
                WellnessSleep = 3.8,
                WellnessStress = 3.4,
                WellnessFatigue = 3.1,
                WellnessMusclePain = 3.6,
                WellnessMood = 4.2,
                Achievements = new() { ("Campeonato Nacional de Boccia", today.AddDays(-20), "plata", 2, "Bogotá") },
            };
        }
    }
}
