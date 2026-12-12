using BocciaCoaching.Data;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Statistics;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>ES: "Mi resumen" del atleta (pantalla de inicio).</summary>
public class AthleteHomeServiceTests
{
    private static readonly DateTime Today = new(2026, 12, 12); // sábado
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid TeamId = Guid.NewGuid();

    private static ApplicationDbContext Db()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Users.Add(new User { UserId = Ana, FirstName = "Ana", Email = "a@x.com", CreatedAt = Today });
        var macro = new Macrocycle { MacrocycleId = Guid.NewGuid(), AthleteId = Ana, AthleteName = "Ana", Name = "Temporada 2026", TeamId = TeamId, StartDate = Today.AddMonths(-2), EndDate = Today.AddMonths(2), CreatedAt = Today };
        db.Macrocycles.Add(macro);
        var week = new Microcycle { MicrocycleId = Guid.NewGuid(), MacrocycleId = macro.MacrocycleId, Number = 14, StartDate = new DateTime(2026, 12, 7), EndDate = new DateTime(2026, 12, 13), Type = "Precompetitivo" };
        db.Microcycles.Add(week);
        void S(string day, string status, int? rpe)
            => db.TrainingSessions.Add(new TrainingSession { TrainingSessionId = Guid.NewGuid(), MicrocycleId = week.MicrocycleId, DayOfWeek = day, Status = status, Duration = 60, AthleteRpe = rpe, PlannedRpe = 6 });
        S("lunes", "finalizada", 7);
        S("miercoles", "programada", null);
        S("jueves", "finalizada", 5);
        S("sabado", "programada", null);
        db.MacrocycleEvents.Add(new MacrocycleEvent { MacrocycleId = macro.MacrocycleId, Name = "Campeonato Nacional", Type = "competencia", StartDate = Today.AddDays(23), EndDate = Today.AddDays(26) });
        db.DailyWellnessAssessments.Add(new DailyWellness { DailyWellnessId = Guid.NewGuid(), AthleteId = Ana, AssessmentDate = Today, AverageScore = 4.2, ReadinessLevel = "Green", Sleep = 3, Fatigue = 4, MusclePain = 5, Stress = 4, Mood = 5, CreatedAt = Today });
        // Hace 100 días: entra en el historial (para comparar períodos) pero no en el promedio de 14 días.
        db.DailyWellnessAssessments.Add(new DailyWellness { DailyWellnessId = Guid.NewGuid(), AthleteId = Ana, AssessmentDate = Today.AddDays(-100), AverageScore = 2.0, ReadinessLevel = "Red", CreatedAt = Today.AddDays(-100) });
        foreach (var (d, eff) in new[] { (Today.AddDays(-60), 21.1), (Today.AddDays(-4), 30.6) })
        {
            var ev = new AssessStrength { AssessStrengthId = Guid.NewGuid(), TeamId = TeamId, EvaluationDate = d, CreatedAt = d, State = "T" };
            db.AssessStrengths.Add(ev);
            db.StrengthStatistics.Add(new StrengthStatistics { StrengthStatisticsId = Guid.NewGuid(), AthleteId = Ana, AssessStrengthId = ev.AssessStrengthId, EffectivenessPercentage = eff });
        }
        db.SaveChanges();
        return db;
    }

    [Fact]
    public async Task Arma_hoy_semana_mes_bienestar_pruebas_y_proximo_evento()
    {
        var r = await new AthleteHomeService(Db(), NullLogger<AthleteHomeService>.Instance).GetAsync(Ana, Today);
        r.Success.Should().BeTrue();
        var d = r.Data!;

        d.TodaySessions.Should().ContainSingle().Which.MicrocycleNumber.Should().Be(14);
        d.Week.Should().HaveCount(7);
        d.Week.Select(x => x.Status).Should().Equal("done", "rest", "missed", "done", "rest", "pending", "rest");
        d.WeekLoad.Should().Be(720); // 7×60 + 5×60
        d.WeekRpe.Should().Be(6);
        d.MonthDue.Should().Be(3);   // la de hoy aún no vence
        d.MonthDone.Should().Be(2);
        d.Wellness.Should().HaveCount(2);
        d.Wellness.Last().Sleep.Should().Be(3);
        d.WellnessAverage.Should().Be(4.2);
        var fuerza = d.Tests.Single(t => t.Key == "fuerza");
        fuerza.Last.Should().Be(30.6);
        fuerza.Previous.Should().Be(21.1);
        d.NextEvent!.DaysLeft.Should().Be(23);
    }
}
