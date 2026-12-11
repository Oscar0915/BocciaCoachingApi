using BocciaCoaching.Data;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Services.Planning;
using BocciaCoaching.Utils;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>ES: Doble carga: la Selección tiene prioridad sobre el equipo regional.</summary>
public class DoubleLoadTests
{
    private static readonly Guid Athlete = Guid.NewGuid();
    private static readonly Guid NationalCoach = Guid.NewGuid();
    private static readonly Guid RegionalCoach = Guid.NewGuid();
    private static readonly Guid NationalTeam = Guid.NewGuid();
    private static readonly Guid RegionalTeam = Guid.NewGuid();
    private static readonly Guid RegionalMicro = Guid.NewGuid();
    private static readonly DateTime Monday = new(2026, 12, 7);

    private static (ApplicationDbContext Db, DoubleLoadService Service) Setup()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options);

        foreach (var (id, name) in new[] { (Athlete, "Ana"), (NationalCoach, "Nico"), (RegionalCoach, "Rita") })
            db.Users.Add(new User { UserId = id, FirstName = name, Email = $"{name}@x.com", CreatedAt = DateTime.UtcNow });
        db.UserRoles.Add(new UserRol { Id = Guid.NewGuid(), UserId = NationalCoach, RolId = RoleIds.Coach });
        db.UserRoles.Add(new UserRol { Id = Guid.NewGuid(), UserId = RegionalCoach, RolId = RoleIds.Coach });

        db.Teams.Add(new Team { TeamId = NationalTeam, CoachId = NationalCoach, NameTeam = "Selección Colombia", Level = "federacion", Status = true });
        db.Teams.Add(new Team { TeamId = RegionalTeam, CoachId = RegionalCoach, NameTeam = "Córdoba", Level = "regional", Status = true });
        db.TeamsUsers.Add(new TeamUser { IdTeamUser = Guid.NewGuid(), UserId = Athlete, TeamId = NationalTeam, Status = true });
        db.TeamsUsers.Add(new TeamUser { IdTeamUser = Guid.NewGuid(), UserId = Athlete, TeamId = RegionalTeam, Status = true });

        var nationalMacro = Guid.NewGuid();
        var regionalMacro = Guid.NewGuid();
        db.Macrocycles.Add(new Macrocycle { MacrocycleId = nationalMacro, AthleteId = Athlete, TeamId = NationalTeam, CoachId = NationalCoach, StartDate = Monday.AddDays(-30), EndDate = Monday.AddDays(60) });
        db.Macrocycles.Add(new Macrocycle { MacrocycleId = regionalMacro, AthleteId = Athlete, TeamId = RegionalTeam, CoachId = RegionalCoach, StartDate = Monday.AddDays(-30), EndDate = Monday.AddDays(60) });

        var nationalMicro = Guid.NewGuid();
        db.Microcycles.Add(new Microcycle { MicrocycleId = nationalMicro, MacrocycleId = nationalMacro, StartDate = Monday, EndDate = Monday.AddDays(6), Type = "ordinario" });
        db.Microcycles.Add(new Microcycle { MicrocycleId = RegionalMicro, MacrocycleId = regionalMacro, StartDate = Monday, EndDate = Monday.AddDays(6), Type = "ordinario" });

        // La Selección entrena el martes y el jueves (cancelada: no cuenta), y concentra el sábado.
        db.TrainingSessions.Add(new TrainingSession { TrainingSessionId = Guid.NewGuid(), MicrocycleId = nationalMicro, DayOfWeek = "Martes", Status = "programada" });
        db.TrainingSessions.Add(new TrainingSession { TrainingSessionId = Guid.NewGuid(), MicrocycleId = nationalMicro, DayOfWeek = "jueves", Status = "cancelada" });
        db.MacrocycleEvents.Add(new MacrocycleEvent { MacrocycleEventId = Guid.NewGuid(), MacrocycleId = nationalMacro, Name = "Bogotá", Type = "concentracion", StartDate = Monday.AddDays(5), EndDate = Monday.AddDays(5) });
        db.SaveChanges();

        var service = new DoubleLoadService(db, Mock.Of<INotifier>(), NullLogger<DoubleLoadService>.Instance);
        return (db, service);
    }

    [Fact]
    public async Task Regional_week_shows_the_national_days_blocked()
    {
        var (_, service) = Setup();
        var week = await service.WeekAsync(Athlete, RegionalTeam, Monday);

        week.Select(d => d.Day).Should().Equal("martes", "sabado");
        week.Should().OnlyContain(d => d.Blocked && d.Status == DoubleLoadService.NotRequested);
        week[1].Detail.Should().Be("Concentración: Bogotá");
        week[0].NationalTeamName.Should().Be("Selección Colombia");
    }

    [Fact]
    public async Task National_team_plans_without_restrictions()
    {
        var (_, service) = Setup();
        (await service.WeekAsync(Athlete, NationalTeam, Monday)).Should().BeEmpty();
    }

    [Fact]
    public async Task Approved_request_unblocks_the_day()
    {
        var (_, service) = Setup();
        var created = await service.CreateAsync(RegionalCoach, false,
            new CreateDoubleLoadRequestDto { MicrocycleId = RegionalMicro, Day = "martes", Reason = "Fogueo regional" });
        created.Data!.Status.Should().Be(DoubleLoadRequest.Pending);

        (await service.WeekAsync(Athlete, RegionalTeam, Monday))[0].Status.Should().Be(DoubleLoadRequest.Pending);

        // El regional no puede decidir; la Selección sí.
        (await service.DecideAsync(RegionalCoach, false, created.Data.RequestId, new DecideDoubleLoadDto { Approve = true })).Data.Should().BeNull();
        var decided = await service.DecideAsync(NationalCoach, false, created.Data.RequestId, new DecideDoubleLoadDto { Approve = true });
        decided.Data!.Status.Should().Be(DoubleLoadRequest.Approved);

        var week = await service.WeekAsync(Athlete, RegionalTeam, Monday);
        week[0].Blocked.Should().BeFalse();
        week[1].Blocked.Should().BeTrue();
    }

    [Fact]
    public async Task Day_without_national_commitment_needs_no_request()
    {
        var (_, service) = Setup();
        var r = await service.CreateAsync(RegionalCoach, false, new CreateDoubleLoadRequestDto { MicrocycleId = RegionalMicro, Day = "lunes" });
        r.Data.Should().BeNull();
    }

    [Fact]
    public void Date_label_is_in_spanish()
    {
        DoubleLoadService.DateLabel(Monday).Should().Be("lunes 7 dic");
        DoubleLoadService.DayIndex("Miércoles").Should().Be(2);
    }
}
