using BocciaCoaching.Data;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Statistics;
using BocciaCoaching.Utils;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>ES: Resumen transversal del equipo (Estadísticas › Resumen).</summary>
public class TeamOverviewServiceTests
{
    private static readonly DateTime Today = new(2026, 12, 12); // sábado
    private static readonly Guid TeamId = Guid.NewGuid();
    private static readonly Guid Coach = Guid.NewGuid();
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid Beto = Guid.NewGuid();

    private static ApplicationDbContext Db()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        foreach (var (id, name) in new[] { (Ana, "Ana"), (Beto, "Beto") })
        {
            db.Users.Add(new User { UserId = id, FirstName = name, Email = $"{name}@x.com", CreatedAt = Today });
            db.UserRoles.Add(new UserRol { Id = Guid.NewGuid(), UserId = id, RolId = RoleIds.Athlete });
            db.TeamsUsers.Add(new TeamUser { IdTeamUser = Guid.NewGuid(), UserId = id, TeamId = TeamId, Status = true });
        }
        db.Users.Add(new User { UserId = Coach, FirstName = "Coach", Email = "c@x.com", CreatedAt = Today });
        db.Teams.Add(new Team { TeamId = TeamId, CoachId = Coach, NameTeam = "Córdoba", Status = true });

        // Ana: microciclo de la semana pasada (lun 30/11) y de esta (lun 07/12).
        var macro = new Macrocycle { MacrocycleId = Guid.NewGuid(), AthleteId = Ana, AthleteName = "Ana", Name = "Temporada", TeamId = TeamId, CoachId = Coach, StartDate = Today.AddMonths(-2), EndDate = Today.AddMonths(2), CreatedAt = Today };
        db.Macrocycles.Add(macro);
        Microcycle Micro(DateTime monday)
        {
            var m = new Microcycle { MicrocycleId = Guid.NewGuid(), MacrocycleId = macro.MacrocycleId, StartDate = monday, EndDate = monday.AddDays(6), Type = "Carga" };
            db.Microcycles.Add(m);
            return m;
        }
        var prev = Micro(new DateTime(2026, 11, 30));
        var week = Micro(new DateTime(2026, 12, 7));
        void S(Microcycle m, string day, string status, int? rpe, int minutes)
        {
            var start = m.StartDate.AddDays(day switch { "lunes" => 0, "miercoles" => 2, "viernes" => 4, _ => 5 }).AddHours(8);
            db.TrainingSessions.Add(new TrainingSession
            {
                TrainingSessionId = Guid.NewGuid(), MicrocycleId = m.MicrocycleId, DayOfWeek = day, Status = status, Duration = minutes,
                StartTime = status == "finalizada" ? start : null, EndTime = status == "finalizada" ? start.AddMinutes(minutes) : null,
                AthleteRpe = rpe, PlannedRpe = 6,
            });
        }
        S(prev, "lunes", "finalizada", 5, 60);     // 300 UA
        S(prev, "miercoles", "programada", null, 60); // no realizada
        S(week, "lunes", "finalizada", 8, 90);     // 720 UA
        S(week, "miercoles", "finalizada", 8, 90); // 720 UA
        S(week, "viernes", "cancelada", null, 60); // cancelada: no cuenta
        S(week, "sabado", "programada", null, 60); // hoy, aún pendiente: no cuenta como no realizada

        // Bienestar: Beto en riesgo 2 días de la última semana.
        foreach (var (d, lvl, score) in new[] { (Today, "Red", 2.0), (Today.AddDays(-1), "Red", 2.2), (Today.AddDays(-20), "Green", 4.4) })
            db.DailyWellnessAssessments.Add(new DailyWellness { DailyWellnessId = Guid.NewGuid(), AthleteId = Beto, TeamId = TeamId, AssessmentDate = d, AverageScore = score, ReadinessLevel = lvl, CreatedAt = d });

        // Fuerza de Ana: 30 % hace 4 meses, 40 % y 50 % en el período (mejora 10).
        foreach (var (d, eff) in new[] { (Today.AddDays(-120), 30.0), (Today.AddDays(-40), 40.0), (Today.AddDays(-5), 50.0) })
        {
            var ev = new AssessStrength { AssessStrengthId = Guid.NewGuid(), TeamId = TeamId, CoachId = Coach, EvaluationDate = d, CreatedAt = d, State = "T" };
            db.AssessStrengths.Add(ev);
            db.StrengthStatistics.Add(new StrengthStatistics { StrengthStatisticsId = Guid.NewGuid(), AthleteId = Ana, AssessStrengthId = ev.AssessStrengthId, EffectivenessPercentage = eff });
        }
        db.SaveChanges();
        return db;
    }

    [Fact]
    public async Task Calcula_cumplimiento_carga_bienestar_y_pruebas_del_periodo()
    {
        var r = await new TeamOverviewService(Db(), NullLogger<TeamOverviewService>.Instance).GetAsync(TeamId, 90, Today);

        r.Success.Should().BeTrue();
        var d = r.Data!;
        d.BucketUnit.Should().Be("semana");
        d.Kpis.Athletes.Should().Be(2);
        d.Kpis.ActiveAthletes.Should().Be(2);
        d.Kpis.SessionsDone.Should().Be(3);
        d.Kpis.SessionsMissed.Should().Be(1);
        d.Kpis.Compliance.Should().Be(75);
        d.Kpis.Hours.Should().Be(4); // 60 + 90 + 90 min
        d.Kpis.Strength.Should().Be(45); // 40 y 50
        d.Kpis.StrengthPrevious.Should().Be(30);

        var ana = d.Athletes.Single(a => a.Name == "Ana");
        ana.Compliance.Should().Be(75);
        ana.Strength.Should().Be(50);
        // Aguda 1440 UA (7 días) / crónica (1740 / 4 = 435) = 3,31.
        ana.Acwr.Should().Be(3.31);

        var beto = d.Athletes.Single(a => a.Name == "Beto");
        beto.WellnessRed7.Should().Be(2);
        beto.LastEvaluation.Should().BeNull();

        d.Alerts.Should().Contain(a => a.AthleteName == "Beto" && a.Level == "red" && a.Message.Contains("bienestar"));
        d.Alerts.Should().Contain(a => a.AthleteName == "Ana" && a.Level == "red" && a.Message.Contains("pico de carga"));
        d.Alerts.Should().Contain(a => a.AthleteName == "Ana" && a.Level == "green" && a.Message.Contains("fuerza"));
        d.Alerts.First().Level.Should().Be("red");

        d.Improved.Single(x => x.Name == "Ana").Strength.Should().Be(10);
        d.Recent.First().Value.Should().Be(50);
        d.Months.Should().HaveCountGreaterThanOrEqualTo(6);
        var last = d.Buckets.Last();
        last.SessionsDone.Should().Be(2);
        last.LoadPerAthlete.Should().Be(720); // 1440 UA / 2 atletas
        last.WellnessRed.Should().Be(2);
    }

    [Fact]
    public async Task Rango_de_fechas_personalizado()
    {
        var service = new TeamOverviewService(Db(), NullLogger<TeamOverviewService>.Instance);

        // Solo la semana pasada (30/11 a 06/12): 1 realizada y 1 no realizada; sin fuerza en el rango.
        var r = await service.GetRangeAsync(TeamId, new DateTime(2026, 11, 30), new DateTime(2026, 12, 6));
        r.Data!.Days.Should().Be(7);
        r.Data.Kpis.SessionsDone.Should().Be(1);
        r.Data.Kpis.SessionsMissed.Should().Be(1);
        r.Data.Kpis.Strength.Should().BeNull();
        // La fuerza del 07/12 es posterior al rango: el último resultado es el 40 % del 02/11.
        r.Data.Athletes.Single(a => a.Name == "Ana").Strength.Should().Be(40);

        (await service.GetRangeAsync(TeamId, new DateTime(2026, 12, 6), new DateTime(2026, 11, 30)))
            .Success.Should().BeFalse();
        (await service.GetRangeAsync(TeamId, new DateTime(2023, 1, 1), Today))
            .Message.Should().Contain("2 años");
    }

    [Fact]
    public void Agrupa_por_semana_desde_el_lunes_o_por_mes()
    {
        TeamOverviewService.BucketStarts(new DateTime(2026, 12, 3), Today, "semana")
            .Should().Equal(new DateTime(2026, 11, 30), new DateTime(2026, 12, 7));
        TeamOverviewService.BucketStarts(new DateTime(2026, 10, 15), Today, "mes")
            .Should().Equal(new DateTime(2026, 10, 1), new DateTime(2026, 11, 1), new DateTime(2026, 12, 1));
    }
}
