using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Feed;
using BocciaCoaching.Services.Geo;
using BocciaCoaching.Services.Notifications;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace BocciaCoaching.Tests;

public class CommunityProfileTests
{
    [Theory]
    [InlineData("public", false, false, false, true)]
    [InlineData("followers", false, false, false, false)]
    [InlineData("followers", false, true, false, true)]
    [InlineData("followers", false, false, true, false)]
    [InlineData("team", false, true, false, false)]
    [InlineData("team", false, false, true, true)]
    [InlineData("private", false, true, true, false)]
    [InlineData("private", true, false, false, true)]
    [InlineData("rarito", false, true, true, false)]
    public void Visibilidad(string visibility, bool owner, bool follows, bool sameTeam, bool expected)
        => ProfileVisibility.CanSee(visibility, owner, follows, sameTeam).Should().Be(expected);

    [Fact]
    public void Validacion_DeLogrosYExperiencia()
    {
        SaveCommunityItemDto Item(Action<SaveCommunityItemDto> f)
        {
            var d = new SaveCommunityItemDto { Kind = "experience", Title = "Entrenador", StartYear = 2019, Visibility = "public" };
            f(d);
            return d;
        }
        CommunityAbout.Validate(Item(_ => { }), 2026).Should().BeNull();
        CommunityAbout.Validate(Item(d => d.Title = " "), 2026).Should().Be("Escribe el cargo.");
        CommunityAbout.Validate(Item(d => d.Kind = "otro"), 2026).Should().Be("Tipo no válido.");
        CommunityAbout.Validate(Item(d => d.Visibility = "amigos"), 2026).Should().Be("Elige quién puede verlo.");
        CommunityAbout.Validate(Item(d => d.EndYear = 2018), 2026).Should().Be("El año de fin no puede ser anterior al de inicio.");
        CommunityAbout.Validate(Item(d => d.StartYear = 2030), 2026).Should().Be("Año no válido.");
        CommunityAbout.Validate(Item(d => { d.Kind = "achievement"; d.Category = "platino"; }), 2026).Should().Be("Tipo de logro no válido.");
        CommunityAbout.Validate(new UpdateCommunityIntroDto { Bio = new string('a', 1001) }).Should().NotBeNull();
        CommunityAbout.Validate(new UpdateCommunityIntroDto { Visibility = "team", YearsExperience = 12 }).Should().BeNull();
    }

    [Fact]
    public void Orden_ExperienciaActualPrimeroYLuegoLaMasReciente()
    {
        var now = DateTime.UtcNow;
        CommunityProfileItem E(string t, int start, int? end) => new()
        { Kind = "experience", Title = t, StartYear = start, EndYear = end, CreatedAt = now };
        var ordered = CommunityAbout.Order(new[] { E("viejo", 2014, 2016), E("actual", 2019, null), E("medio", 2016, 2019) })
            .Select(i => i.Title);
        ordered.Should().Equal("actual", "medio", "viejo");
    }

    // ── Servicio con base en memoria ──

    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly Guid Follower = Guid.NewGuid();
    private static readonly Guid Teammate = Guid.NewGuid();
    private static readonly Guid Stranger = Guid.NewGuid();
    private static readonly Guid TeamId = Guid.NewGuid();

    private static (FeedService, ApplicationDbContext) Service()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        foreach (var (id, name) in new[] { (Owner, "Oscar"), (Follower, "Fan"), (Teammate, "Ana"), (Stranger, "Otro") })
            db.Users.Add(new User { UserId = id, FirstName = name, Email = $"{name}@x.com", CreatedAt = DateTime.UtcNow });
        db.Teams.Add(new Team { TeamId = TeamId, CoachId = Owner, NameTeam = "Córdoba", Status = true });
        db.TeamsUsers.Add(new TeamUser { IdTeamUser = Guid.NewGuid(), UserId = Teammate, TeamId = TeamId, Status = true });
        db.UserFollows.Add(new UserFollow { UserFollowId = Guid.NewGuid(), FollowerId = Follower, FollowedId = Owner, CreatedAt = DateTime.UtcNow });
        db.SaveChanges();
        return (new FeedService(db, Mock.Of<INotifier>(), Mock.Of<IGeoCatalog>(), Mock.Of<BocciaCoaching.Services.IFileStorageService>()), db);
    }

    [Fact]
    public async Task CadaLectorVeSoloLoQueElDuenoPermite()
    {
        var (svc, _) = Service();
        (await svc.UpdateIntroAsync(Owner, new UpdateCommunityIntroDto { Headline = "Entrenador", Bio = "Hola", Visibility = "followers" }))
            .Status.Should().Be(ResultStatus.Ok);
        foreach (var (title, vis) in new[] { ("Oro", "public"), ("Plata", "followers"), ("Curso", "team"), ("Secreto", "private") })
            await svc.SaveItemAsync(Owner, null, new SaveCommunityItemDto { Kind = "achievement", Category = "gold", Title = title, StartYear = 2024, Visibility = vis });

        var mine = (await svc.AboutAsync(Owner, Owner)).Data;
        mine.IsMe.Should().BeTrue();
        mine.Achievements.Should().HaveCount(4);
        mine.Achievements.Should().OnlyContain(a => a.Visibility != null);
        mine.Intro!.Visibility.Should().Be("followers");

        var fan = (await svc.AboutAsync(Follower, Owner)).Data;
        fan.Intro!.Bio.Should().Be("Hola");
        fan.Intro.Visibility.Should().BeNull();
        fan.Achievements.Select(a => a.Title).Should().BeEquivalentTo("Oro", "Plata");

        var mate = (await svc.AboutAsync(Teammate, Owner)).Data;
        mate.Intro.Should().BeNull();
        mate.Achievements.Select(a => a.Title).Should().BeEquivalentTo("Oro", "Curso");

        var other = (await svc.AboutAsync(Stranger, Owner)).Data;
        other.Intro.Should().BeNull();
        other.Achievements.Select(a => a.Title).Should().Equal("Oro");
    }

    [Fact]
    public async Task SoloElDuenoEditaOBorraSusElementos()
    {
        var (svc, db) = Service();
        await svc.SaveItemAsync(Owner, null, new SaveCommunityItemDto { Kind = "experience", Title = "Entrenador", StartYear = 2019 });
        var id = db.CommunityProfileItems.Single().CommunityProfileItemId;

        (await svc.SaveItemAsync(Stranger, id, new SaveCommunityItemDto { Kind = "experience", Title = "Hackeado" }))
            .Status.Should().Be(ResultStatus.NotFound);
        (await svc.DeleteItemAsync(Stranger, id)).Status.Should().Be(ResultStatus.NotFound);

        var updated = await svc.SaveItemAsync(Owner, id, new SaveCommunityItemDto { Kind = "experience", Title = "Entrenador principal", StartYear = 2019, Visibility = "team" });
        updated.Data.Experience.Single().Title.Should().Be("Entrenador principal");
        (await svc.DeleteItemAsync(Owner, id)).Data.Experience.Should().BeEmpty();
    }

    [Fact]
    public async Task QuienTeBloqueoNoVeTuPerfil()
    {
        var (svc, db) = Service();
        db.UserBlocks.Add(new UserBlock { UserBlockId = Guid.NewGuid(), BlockerId = Owner, BlockedId = Stranger, CreatedAt = DateTime.UtcNow });
        db.SaveChanges();
        (await svc.AboutAsync(Stranger, Owner)).Status.Should().Be(ResultStatus.NotFound);
    }
}
