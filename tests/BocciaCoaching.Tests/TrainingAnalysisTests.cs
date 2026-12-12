using BocciaCoaching.Data;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Planning;
using BocciaCoaching.Services.Statistics;
using BocciaCoaching.Utils;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>ES: Análisis de los ejercicios de entrenamiento (Estadísticas › Entrenamiento).</summary>
public class TrainingAnalysisTests
{
    private static readonly Guid TeamId = Guid.NewGuid();
    private static readonly Guid Coach = Guid.NewGuid();
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly DateTime Monday = new(2026, 12, 7);

    private static ApplicationDbContext Db()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Users.Add(new User { UserId = Ana, FirstName = "Ana", Email = "a@x.com", CreatedAt = Monday });
        db.Users.Add(new User { UserId = Coach, FirstName = "Coach", Email = "c@x.com", CreatedAt = Monday });
        db.UserRoles.Add(new UserRol { Id = Guid.NewGuid(), UserId = Ana, RolId = RoleIds.Athlete });
        db.Teams.Add(new Team { TeamId = TeamId, CoachId = Coach, NameTeam = "Córdoba", Status = true });
        db.TeamsUsers.Add(new TeamUser { IdTeamUser = Guid.NewGuid(), UserId = Ana, TeamId = TeamId, Status = true });
        var macro = new Macrocycle { MacrocycleId = Guid.NewGuid(), AthleteId = Ana, AthleteName = "Ana", Name = "T", TeamId = TeamId, CoachId = Coach, StartDate = Monday.AddMonths(-1), EndDate = Monday.AddMonths(1), CreatedAt = Monday };
        db.Macrocycles.Add(macro);
        var micro = new Microcycle { MicrocycleId = Guid.NewGuid(), MacrocycleId = macro.MacrocycleId, StartDate = Monday, EndDate = Monday.AddDays(6), Type = "Carga" };
        db.Microcycles.Add(micro);
        var session = new TrainingSession
        {
            TrainingSessionId = Guid.NewGuid(), MicrocycleId = micro.MicrocycleId, DayOfWeek = "miercoles", Status = "finalizada",
            Duration = 60, StartTime = Monday.AddDays(2).AddHours(8), EndTime = Monday.AddDays(2).AddHours(9), AthleteRpe = 7, PlannedRpe = 6,
            StartFatigueRpe = 3, EndFatigueRpe = 6,
        };
        db.TrainingSessions.Add(session);
        var part = new SessionPart { SessionPartId = Guid.NewGuid(), TrainingSessionId = session.TrainingSessionId, Name = "Propulsión", Order = 1 };
        db.SessionParts.Add(part);
        var t0 = Monday.AddDays(2).AddHours(8);
        void Sec(int i, string? distance, double? meters, int box, int right, string color, bool own, int hits, int? coachHits = null, int? target = null, int? min = null)
            => db.SessionSections.Add(new SessionSection
            {
                SessionSectionId = Guid.NewGuid(), SessionPartId = part.SessionPartId, Name = "Ap · Aproximación", NumberOfThrows = 10,
                Status = "terminada", Hits = hits, CoachHits = coachHits, Distance = distance, Meters = meters, Box = box, RightHandPercent = right,
                BallColor = color, Modality = "individual", IsOwnDiagonal = own, GoalMode = target == null ? null : "aciertos",
                TargetHits = target, MinHits = min, EndTime = t0.AddMinutes(10 * i), CreatedAt = t0.AddMinutes(i),
            });
        Sec(1, "corta", 2.0, 3, 100, "roja", true, 9, coachHits: 8, target: 8, min: 6);   // inicio
        Sec(2, null, 5.2, 3, 100, "roja", true, 6, target: 8, min: 6);                     // mitad (media por metros)
        Sec(3, "larga", 9.0, 4, 0, "azul", false, 3, coachHits: 2, target: 8, min: 6);    // final, mano izquierda
        db.SaveChanges();
        return db;
    }

    [Fact]
    public async Task Separa_por_distancia_metros_cajon_mano_color_diagonal_momento_y_metas()
    {
        var catalog = new Mock<ITechnicalCatalogService>();
        catalog.Setup(c => c.GetNamesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(TechnicalNames.Empty);
        var service = new TrainingIndicatorsService(Db(), catalog.Object);

        var r = await service.GetAsync(Coach, false, TeamId, null, Monday, Monday.AddDays(6));
        r.Success.Should().BeTrue();
        var an = r.Data!.Analysis;

        an.ByRange.Select(g => (g.Key, g.Hits)).Should().Equal(("corta", 9), ("media", 6), ("larga", 3));
        an.ByMeters.Select(g => g.Label).Should().Equal("2 m", "5 m", "9 m");
        an.ByBox.Select(g => (g.Key, g.Scored, g.Hits)).Should().Equal(("3", 20, 15), ("4", 10, 3));
        an.ByHand.Select(g => g.Key).Should().Equal("derecha", "izquierda");
        an.ByColor.Select(g => g.Key).Should().BeEquivalentTo("roja", "azul");
        an.ByDiagonal.Select(g => g.Key).Should().Equal("propia", "contraria");
        an.BySessionMoment.Select(g => g.Hits).Should().Equal(9, 6, 3);
        an.ByWeekday.Single().Key.Should().Be("mie");
        an.ByWeekday.Single().Sessions.Should().Be(1);
        (an.GoalsReached, an.GoalsMinimum, an.GoalsMissed).Should().Be((1, 1, 1));
        (an.ValidatedSets, an.ValidatedAthleteHits, an.ValidatedCoachHits).Should().Be((2, 12, 10));
        an.Minutes.Should().Be(60);
        an.WeeklyLoad.Should().Be(420); // 7 × 60 min, 1 atleta, 1 semana
        an.RpeWeeks.Single().EndFatigue.Should().Be(6);
    }

    [Theory]
    [InlineData("media", 9.0, "media")]
    [InlineData(null, 4.0, "corta")]
    [InlineData(null, 4.5, "media")]
    [InlineData(null, 7.5, "larga")]
    [InlineData(null, null, null)]
    public void Rango_por_marca_o_por_metros(string? distance, double? meters, string? expected)
        => TrainingIndicatorsService.RangeOf(distance, meters).Should().Be(expected);
}
