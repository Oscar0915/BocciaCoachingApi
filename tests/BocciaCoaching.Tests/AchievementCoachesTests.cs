using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.Achievements;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Achievements;
using BocciaCoaching.Services.Feed;
using BocciaCoaching.Services.Geo;
using BocciaCoaching.Services.Notifications;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>Un logro del atleta con varios entrenadores y su sección en el perfil de cada entrenador.</summary>
public class AchievementCoachesTests
{
    private static readonly Guid Athlete = Guid.NewGuid();
    private static readonly Guid Juan = Guid.NewGuid();   // club
    private static readonly Guid Laura = Guid.NewGuid();  // selección
    private static readonly Guid Outsider = Guid.NewGuid();
    private static readonly Guid Stranger = Guid.NewGuid();

    private sealed record Ctx(ApplicationDbContext Db, AchievementService Achievements, FeedService Feed, Mock<INotifier> Notifier);

    private static Ctx Create()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        foreach (var (id, name) in new[] { (Athlete, "Cristian"), (Juan, "Juan"), (Laura, "Laura"), (Outsider, "Otro"), (Stranger, "Visitante") })
            db.Users.Add(new User { UserId = id, FirstName = name, LastName = "X", Email = $"{name}@x.com", CreatedAt = DateTime.UtcNow });
        var club = Guid.NewGuid();
        var national = Guid.NewGuid();
        db.Teams.Add(new Team { TeamId = club, CoachId = Juan, NameTeam = "Club Montería", Status = true });
        db.Teams.Add(new Team { TeamId = national, CoachId = Laura, NameTeam = "Selección Colombia", Status = true });
        db.TeamsUsers.Add(new TeamUser { IdTeamUser = Guid.NewGuid(), UserId = Athlete, TeamId = club, Status = true });
        db.TeamsUsers.Add(new TeamUser { IdTeamUser = Guid.NewGuid(), UserId = Athlete, TeamId = national, Status = true });
        db.SaveChanges();
        var notifier = new Mock<INotifier>();
        return new Ctx(db, new AchievementService(db, notifier.Object), new FeedService(db, notifier.Object, Mock.Of<IGeoCatalog>(), Mock.Of<BocciaCoaching.Services.IFileStorageService>()), notifier);
    }

    private static AchievementDto Gold(params AchievementCoachRefDto[] coaches) => new()
    {
        Tournament = "Copa Andina",
        EventDate = DateTime.Today.AddDays(-2),
        Level = "internacional",
        Medal = "oro",
        Coaches = coaches.ToList(),
    };

    [Fact]
    public async Task UnLogroConVariosEntrenadores_AvisaACadaUno()
    {
        var c = Create();
        var r = await c.Achievements.SaveAsync(Athlete, null, Gold(new() { CoachId = Juan }, new() { CoachId = Laura }, new() { Name = "Pedro Ruiz" }));

        r.Status.Should().Be(ResultStatus.Ok);
        r.Data.Coaches!.Select(x => x.Name).Should().Equal("Juan X", "Laura X", "Pedro Ruiz");
        r.Data.CoachId.Should().Be(Juan); // el primero, por compatibilidad
        c.Db.AthleteAchievementCoaches.Count().Should().Be(3);
        c.Notifier.Verify(n => n.NotifyAsync(It.IsAny<Guid>(), Athlete, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<Guid?>(), It.IsAny<CancellationToken>(), It.IsAny<string?>()), Times.Exactly(2));

        var list = await c.Achievements.ListAsync(Athlete, Athlete, false);
        list.Data.Items.Single().Coaches!.Should().HaveCount(3);
    }

    [Fact]
    public async Task EntrenadorFueraDeSusEquipos_NoSePuedeMarcar()
    {
        var c = Create();
        var r = await c.Achievements.SaveAsync(Athlete, null, Gold(new() { CoachId = Outsider }));
        r.Status.Should().Be(ResultStatus.Invalid);
    }

    [Fact]
    public async Task ElEntrenadorDecideSiSeMuestraEnSuPerfil()
    {
        var c = Create();
        var saved = await c.Achievements.SaveAsync(Athlete, null, Gold(new() { CoachId = Juan }, new() { CoachId = Laura }, new() { Name = "Pedro Ruiz" }));
        var id = saved.Data.AchievementId!.Value;

        var juanSeen = (await c.Feed.AboutAsync(Stranger, Juan)).Data.Athletes!;
        juanSeen.Gold.Should().Be(1);
        var item = juanSeen.Items.Single();
        item.AthleteName.Should().Be("Cristian X");
        item.OtherCoaches.Should().BeEquivalentTo("Laura X", "Pedro Ruiz");
        item.Hidden.Should().BeFalse();

        // Juan lo oculta: los demás ya no lo ven; él sí, marcado como oculto.
        await c.Feed.ShowAthleteAchievementAsync(Juan, id, false);
        (await c.Feed.AboutAsync(Stranger, Juan)).Data.Athletes.Should().BeNull();
        var own = (await c.Feed.AboutAsync(Juan, Juan)).Data.Athletes!;
        own.Items.Single().Hidden.Should().BeTrue();
        own.Gold.Should().Be(0);
        // A Laura no le afecta.
        (await c.Feed.AboutAsync(Stranger, Laura)).Data.Athletes!.Items.Should().HaveCount(1);

        // Laura deja la sección solo para ella.
        await c.Feed.SetAthletesVisibilityAsync(Laura, "private");
        (await c.Feed.AboutAsync(Stranger, Laura)).Data.Athletes.Should().BeNull();
        (await c.Feed.AboutAsync(Laura, Laura)).Data.Athletes!.Visibility.Should().Be("private");

        // Quien no es el entrenador marcado no puede cambiarlo.
        (await c.Feed.ShowAthleteAchievementAsync(Stranger, id, true)).Status.Should().Be(ResultStatus.NotFound);
    }

    [Fact]
    public async Task AlEditarElLogro_SeConservaLaDecisionDelEntrenador()
    {
        var c = Create();
        var saved = await c.Achievements.SaveAsync(Athlete, null, Gold(new() { CoachId = Juan }, new() { CoachId = Laura }));
        var id = saved.Data.AchievementId!.Value;
        await c.Feed.ShowAthleteAchievementAsync(Juan, id, false);
        c.Notifier.Invocations.Clear();

        var edited = Gold(new() { CoachId = Juan });
        edited.Tournament = "Copa Andina 2026";
        await c.Achievements.SaveAsync(Athlete, id, edited);

        var link = c.Db.AthleteAchievementCoaches.AsNoTracking().Single();
        link.CoachId.Should().Be(Juan);
        link.ShowOnProfile.Should().BeFalse();
        c.Notifier.Invocations.Should().BeEmpty(); // Juan ya estaba marcado
    }

    [Fact]
    public async Task LogroAntiguoConUnSoloEntrenador_SigueFuncionando()
    {
        var c = Create();
        var dto = Gold();
        dto.Coaches = null;
        dto.CoachId = Laura;
        var r = await c.Achievements.SaveAsync(Athlete, null, dto);
        r.Data.Coaches!.Single().CoachId.Should().Be(Laura);
        (await c.Feed.AboutAsync(Stranger, Laura)).Data.Athletes!.Items.Should().HaveCount(1);
    }
}
