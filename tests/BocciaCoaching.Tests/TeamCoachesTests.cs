using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.Email;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Notification;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Interfaces;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Services.TeamCoaches;
using BocciaCoaching.Utils;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>Invitar entrenadores a un equipo, verlos, quitarlos y salir del equipo.</summary>
public class TeamCoachesTests
{
    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly Guid Camilo = Guid.NewGuid();   // entrenador ya en el equipo
    private static readonly Guid Laura = Guid.NewGuid();    // entrenadora con cuenta, fuera del equipo
    private static readonly Guid Ana = Guid.NewGuid();      // deportista
    private static readonly Guid TeamId = Guid.NewGuid();

    private sealed record Ctx(ApplicationDbContext Db, TeamCoachesService Coaches, TeamInvitationService Invites, Mock<IEmailService> Mail);

    private static Ctx Create()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        foreach (var (id, name, role) in new[]
                 {
                     (Owner, "Oscar", RoleIds.Coach), (Camilo, "Camilo", RoleIds.Coach),
                     (Laura, "Laura", RoleIds.Coach), (Ana, "Ana", RoleIds.Athlete),
                 })
        {
            db.Users.Add(new User { UserId = id, FirstName = name, LastName = "X", Email = $"{name.ToLower()}@x.com", CreatedAt = DateTime.UtcNow });
            db.UserRoles.Add(new UserRol { Id = Guid.NewGuid(), UserId = id, RolId = role, DateCreation = DateTime.UtcNow });
        }
        db.Teams.Add(new Team { TeamId = TeamId, CoachId = Owner, NameTeam = "Histórico BC4", Status = true });
        db.TeamsUsers.Add(new TeamUser { IdTeamUser = Guid.NewGuid(), TeamId = TeamId, UserId = Camilo, Status = true, DateCreation = DateTime.Now.AddDays(-5) });
        db.TeamsUsers.Add(new TeamUser { IdTeamUser = Guid.NewGuid(), TeamId = TeamId, UserId = Ana, Status = true, DateCreation = DateTime.Now });
        db.SaveChanges();

        var mail = new Mock<IEmailService>();
        mail.Setup(m => m.SendTeamInvitationEmailAsync(It.IsAny<TeamInvitationEmailDto>())).ReturnsAsync(true);
        var invites = new TeamInvitationService(db, mail.Object, Mock.Of<INotifier>(),
            new ConfigurationBuilder().Build(), NullLogger<TeamInvitationService>.Instance);
        return new Ctx(db, new TeamCoachesService(db, Mock.Of<INotifier>()), invites, mail);
    }

    [Fact]
    public async Task Lista_ResponsableYEntrenadores_SinDeportistas()
    {
        var c = Create();
        var r = (await c.Coaches.ListAsync(Owner, TeamId)).Data;
        r.CanManage.Should().BeTrue();
        r.AthleteCount.Should().Be(1);
        r.Coaches.Select(x => (x.UserId, x.IsOwner)).Should().Equal((Owner, true), (Camilo, false));

        (await c.Coaches.ListAsync(Camilo, TeamId)).Data.CanManage.Should().BeFalse();
        (await c.Coaches.ListAsync(Ana, TeamId)).Status.Should().Be(ResultStatus.Forbidden);
    }

    [Fact]
    public async Task SoloElResponsableInvitaEntrenadores_YElRolDebeCoincidir()
    {
        var c = Create();
        (await c.Invites.InviteAsync(Camilo, TeamId, new InviteToTeamDto { Email = "laura@x.com", Role = "coach" }))
            .Status.Should().Be(ResultStatus.Forbidden);

        var ok = await c.Invites.InviteAsync(Owner, TeamId, new InviteToTeamDto { Email = "laura@x.com", Role = "coach" });
        ok.Status.Should().Be(ResultStatus.Ok);
        ok.Data.HasAccount.Should().BeTrue();
        c.Db.NotificationMessage.Single(n => n.ReceiverId == Laura).Message.Should().Contain("ser entrenador");
        c.Mail.Verify(m => m.SendTeamInvitationEmailAsync(It.Is<TeamInvitationEmailDto>(d => d.AsCoach)), Times.Once);

        var athleteAccount = Guid.NewGuid();
        c.Db.Users.Add(new User { UserId = athleteAccount, FirstName = "Pedro", LastName = "Y", Email = "pedro@x.com", CreatedAt = DateTime.UtcNow });
        c.Db.UserRoles.Add(new UserRol { Id = Guid.NewGuid(), UserId = athleteAccount, RolId = RoleIds.Athlete, DateCreation = DateTime.UtcNow });
        c.Db.SaveChanges();
        (await c.Invites.InviteAsync(Owner, TeamId, new InviteToTeamDto { Email = "pedro@x.com", Role = "coach" }))
            .Status.Should().Be(ResultStatus.Invalid);
        // Como deportista no se puede sumar a un entrenador por error.
        var asAthlete = await c.Invites.InviteAsync(Owner, TeamId, new InviteToTeamDto { Email = "laura@x.com" });
        asAthlete.Status.Should().Be(ResultStatus.Invalid);
    }

    [Fact]
    public async Task SinCuenta_GuardaElRolParaElRegistro()
    {
        var c = Create();
        var r = await c.Invites.InviteAsync(Owner, TeamId, new InviteToTeamDto { Email = "nuevo@club.co", Role = "coach" });
        r.Data.Status.Should().Be("pending-account");
        var inv = c.Db.TeamEmailInvitations.Single();
        inv.Role.Should().Be(TeamInviteRoles.Coach);
        (await c.Invites.GetByTokenAsync(inv.Token)).Data.Role.Should().Be("coach");
    }

    [Fact]
    public async Task QuitarYSalir()
    {
        var c = Create();
        (await c.Coaches.RemoveAsync(Camilo, TeamId, Owner)).Status.Should().Be(ResultStatus.Invalid);
        (await c.Coaches.RemoveAsync(Ana, TeamId, Camilo)).Status.Should().Be(ResultStatus.Forbidden);
        (await c.Coaches.RemoveAsync(Owner, TeamId, Ana)).Status.Should().Be(ResultStatus.NotFound); // deportista: no es entrenador

        (await c.Coaches.RemoveAsync(Camilo, TeamId, Camilo)).Status.Should().Be(ResultStatus.Ok);
        (await c.Coaches.ListAsync(Owner, TeamId)).Data.Coaches.Should().ContainSingle();
        (await c.Coaches.ListAsync(Camilo, TeamId)).Status.Should().Be(ResultStatus.Forbidden);
    }

    [Fact]
    public void Rol_PorDefectoDeportista()
    {
        TeamInviteRoles.Normalize(null).Should().Be("athlete");
        TeamInviteRoles.Normalize(" Coach ").Should().Be("coach");
        TeamInviteRoles.Normalize("admin").Should().Be("athlete");
    }
}
