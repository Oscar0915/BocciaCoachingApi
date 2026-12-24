using BocciaCoaching.Data;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Competitions;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Utils;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>Competencias: convocatoria con notificación y resultados que alimentan el palmarés.</summary>
public class CompetitionTests
{
    private static readonly Guid Coach = Guid.NewGuid();
    private static readonly Guid OtherCoach = Guid.NewGuid();
    private static readonly Guid Nicol = Guid.NewGuid();
    private static readonly Guid Juan = Guid.NewGuid();
    private static readonly Guid Ajena = Guid.NewGuid();
    private static readonly Guid LigaAdmin = Guid.NewGuid();
    private static readonly Guid Liga = Guid.NewGuid();

    private sealed record Ctx(ApplicationDbContext Db, Mock<INotifier> Notifier, CompetitionService Service);

    private static Ctx Setup()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options);
        void User(Guid id, string name, Guid role)
        {
            db.Users.Add(new User { UserId = id, FirstName = name, LastName = "X", Email = $"{name.ToLowerInvariant()}@x.com", CreatedAt = DateTime.UtcNow });
            db.UserRoles.Add(new UserRol { Id = Guid.NewGuid(), UserId = id, RolId = role, DateCreation = DateTime.UtcNow });
        }
        User(Coach, "Oscar", RoleIds.Coach);
        User(OtherCoach, "Pedro", RoleIds.Coach);
        User(Nicol, "Nicol", RoleIds.Athlete);
        db.Users.Local.Single(u => u.UserId == Nicol).Language = "en";
        User(Juan, "Juan", RoleIds.Athlete);
        User(Ajena, "Sara", RoleIds.Athlete);
        User(LigaAdmin, "Lina", RoleIds.Coach);

        // Equipo del entrenador con Nicol y Juan; Sara es de otro entrenador.
        var team = Guid.NewGuid();
        var other = Guid.NewGuid();
        db.Teams.Add(new Team { TeamId = team, NameTeam = "Córdoba BC3", CoachId = Coach, CreatedAt = DateTime.UtcNow });
        db.Teams.Add(new Team { TeamId = other, NameTeam = "Ajeno", CoachId = OtherCoach, CreatedAt = DateTime.UtcNow });
        db.TeamsUsers.Add(new TeamUser { IdTeamUser = Guid.NewGuid(), TeamId = team, UserId = Nicol, Status = true, DateCreation = DateTime.UtcNow });
        db.TeamsUsers.Add(new TeamUser { IdTeamUser = Guid.NewGuid(), TeamId = team, UserId = Juan, Status = true, DateCreation = DateTime.UtcNow });
        db.TeamsUsers.Add(new TeamUser { IdTeamUser = Guid.NewGuid(), TeamId = other, UserId = Ajena, Status = true, DateCreation = DateTime.UtcNow });

        // Entidad que administra Lina, con Nicol como atleta.
        db.Organizations.Add(new Organization { OrganizationId = Liga, Name = "Liga Córdoba", Kind = "liga", CoachSeats = 2, AthleteSeats = 10 });
        void Member(Guid userId, string role) => db.OrganizationMembers.Add(new OrganizationMember
        {
            OrganizationMemberId = Guid.NewGuid(), OrganizationId = Liga, UserId = userId,
            Role = role, Status = "active", InvitedAt = DateTime.UtcNow, JoinedAt = DateTime.UtcNow,
        });
        Member(LigaAdmin, "admin");
        Member(Nicol, "athlete");
        db.SaveChanges();

        var notifier = new Mock<INotifier>();
        return new Ctx(db, notifier, new CompetitionService(db, notifier.Object));
    }

    [Fact]
    public async Task Convoca_solo_a_sus_atletas_y_les_notifica()
    {
        var c = Setup();
        var created = await c.Service.SaveAsync(Coach, null, new SaveCompetitionDto
        {
            Name = "Nacional de Boccia", Level = "nacional", Location = "Bogotá",
            StartDate = DateTime.UtcNow.Date.AddDays(20),
        });
        created.Success.Should().BeTrue(created.Message);
        var id = created.Data!.CompetitionId;

        var outsider = await c.Service.ConvokeAsync(Coach, id, new ConvokeAthletesDto { AthleteIds = { Ajena } });
        outsider.Success.Should().BeFalse();

        var ok = await c.Service.ConvokeAsync(Coach, id, new ConvokeAthletesDto { AthleteIds = { Nicol, Juan } });
        ok.Success.Should().BeTrue(ok.Message);
        ok.Data!.Athletes.Should().HaveCount(2);
        // Nicol usa la app en inglés: su convocatoria llega traducida.
        c.Notifier.Verify(n => n.NotifyAsync(Nicol, Coach, NotificationKinds.General,
            It.Is<string>(t => t.Contains("Call-up")), It.IsAny<string>(), id, It.IsAny<CancellationToken>(), CompetitionService.Target), Times.Once);
        c.Notifier.Verify(n => n.NotifyAsync(Juan, Coach, NotificationKinds.General,
            It.Is<string>(t => t.Contains("Convocatoria")), It.IsAny<string>(), id, It.IsAny<CancellationToken>(), CompetitionService.Target), Times.Once);

        // Otro entrenador no la gestiona.
        (await c.Service.ConvokeAsync(OtherCoach, id, new ConvokeAthletesDto { AthleteIds = { Ajena } })).Success.Should().BeFalse();
    }

    [Fact]
    public async Task Los_resultados_crean_el_palmares_y_marcan_la_competencia()
    {
        var c = Setup();
        var comp = (await c.Service.SaveAsync(Coach, null, new SaveCompetitionDto
        {
            Name = "Regional Córdoba", Level = "regional", StartDate = DateTime.UtcNow.Date.AddDays(-2),
        })).Data!;
        await c.Service.ConvokeAsync(Coach, comp.CompetitionId, new ConvokeAthletesDto { AthleteIds = { Nicol } });

        var results = await c.Service.SaveResultsAsync(Coach, comp.CompetitionId, new SaveCompetitionResultsDto
        {
            Results = { new CompetitionResultDto { AthleteId = Nicol, Medal = "oro", Position = 1 } },
        });
        results.Success.Should().BeTrue(results.Message);
        results.Data!.Status.Should().Be("done");

        var logro = await c.Db.AthleteAchievements.SingleAsync();
        logro.AthleteId.Should().Be(Nicol);
        logro.Tournament.Should().Be("Regional Córdoba");
        logro.Medal.Should().Be("oro");
        logro.CoachId.Should().Be(Coach);

        // Corregir el resultado actualiza la misma entrada del palmarés, sin duplicar.
        var again = await c.Service.SaveResultsAsync(Coach, comp.CompetitionId, new SaveCompetitionResultsDto
        {
            Results = { new CompetitionResultDto { AthleteId = Nicol, Medal = "plata", Position = 2 } },
        });
        again.Success.Should().BeTrue(again.Message);
        (await c.Db.AthleteAchievements.CountAsync()).Should().Be(1);
        (await c.Db.AthleteAchievements.SingleAsync()).Medal.Should().Be("plata");

        var mine = await c.Service.MineAsync(Nicol);
        mine.Data.Should().HaveCount(1);
        mine.Data![0].Medal.Should().Be("plata");
        mine.Data[0].ByName.Should().Be("Oscar X");
    }

    [Fact]
    public async Task La_entidad_convoca_a_sus_atletas_y_cancelar_avisa()
    {
        var c = Setup();
        var comp = (await c.Service.SaveAsync(LigaAdmin, null, new SaveCompetitionDto
        {
            Name = "Copa Liga", Level = "regional", StartDate = DateTime.UtcNow.Date.AddDays(10), OrganizationId = Liga,
        })).Data!;

        // Juan no es de la entidad.
        (await c.Service.ConvokeAsync(LigaAdmin, comp.CompetitionId, new ConvokeAthletesDto { AthleteIds = { Juan } })).Success.Should().BeFalse();
        (await c.Service.ConvokeAsync(LigaAdmin, comp.CompetitionId, new ConvokeAthletesDto { AthleteIds = { Nicol } })).Success.Should().BeTrue();

        var cancelled = await c.Service.CancelAsync(LigaAdmin, comp.CompetitionId);
        cancelled.Success.Should().BeTrue();
        cancelled.Data!.Status.Should().Be("cancelled");
        c.Notifier.Verify(n => n.NotifyAsync(Nicol, LigaAdmin, NotificationKinds.General,
            "Competition cancelled", It.IsAny<string>(), comp.CompetitionId, It.IsAny<CancellationToken>(), CompetitionService.Target), Times.Once);

        // El entrenador de siempre no gestiona la de la entidad.
        (await c.Service.CancelAsync(Coach, comp.CompetitionId)).Success.Should().BeFalse();
    }

    [Fact]
    public void Las_categorias_se_guardan_como_lista()
    {
        CompetitionService.NormalizeCategories("bc3, BC1").Should().Be("BC1,BC3");
        CompetitionService.NormalizeCategories("Todas").Should().Be("BC1,BC2,BC3,BC4");
        CompetitionService.NormalizeCategories("BC2").Should().Be("BC2");
        CompetitionService.NormalizeCategories("  ").Should().BeNull();
        CompetitionService.NormalizeCategories("Abierta").Should().Be("Abierta");
    }

    [Fact]
    public async Task Convocatorias_del_atleta_para_el_macro_y_categoria_del_palmares()
    {
        var c = Setup();
        c.Db.Users.Single(u => u.UserId == Nicol).Category = "BC3";
        c.Db.SaveChanges();
        var start = DateTime.UtcNow.Date.AddDays(30);
        var nacional = (await c.Service.SaveAsync(Coach, null, new SaveCompetitionDto
        {
            Name = "Nacional", Level = "nacional", Category = "BC1,BC3", StartDate = start, EndDate = start.AddDays(4),
        })).Data!;
        nacional.Category.Should().Be("BC1,BC3");
        var liga = (await c.Service.SaveAsync(LigaAdmin, null, new SaveCompetitionDto
        {
            Name = "Copa Liga", Level = "regional", Category = "todas", StartDate = start.AddDays(60), OrganizationId = Liga,
        })).Data!;
        var lejana = (await c.Service.SaveAsync(Coach, null, new SaveCompetitionDto
        {
            Name = "Lejana", Level = "local", StartDate = start.AddDays(400),
        })).Data!;
        await c.Service.ConvokeAsync(Coach, nacional.CompetitionId, new ConvokeAthletesDto { AthleteIds = { Nicol, Juan } });
        await c.Service.ConvokeAsync(LigaAdmin, liga.CompetitionId, new ConvokeAthletesDto { AthleteIds = { Nicol } });
        await c.Service.ConvokeAsync(Coach, lejana.CompetitionId, new ConvokeAthletesDto { AthleteIds = { Nicol } });

        // El entrenador ve también la convocatoria de la entidad, dentro de las fechas del macro.
        var conv = await c.Service.AthleteConvocationsAsync(Coach, Nicol, start.AddDays(-10), start.AddDays(200));
        conv.Success.Should().BeTrue(conv.Message);
        conv.Data!.Select(x => x.Name).Should().Equal("Nacional", "Copa Liga");

        // Una cancelada ya no aparece; otro entrenador no puede verlas.
        await c.Service.CancelAsync(LigaAdmin, liga.CompetitionId);
        (await c.Service.AthleteConvocationsAsync(LigaAdmin, Nicol, null, null)).Data!.Select(x => x.Name).Should().Equal("Nacional", "Lejana");
        (await c.Service.AthleteConvocationsAsync(OtherCoach, Nicol, null, null)).Success.Should().BeFalse();

        // En el palmarés queda la categoría de cada atleta dentro de las de la competencia.
        await c.Service.SaveResultsAsync(Coach, nacional.CompetitionId, new SaveCompetitionResultsDto
        {
            Results = { new CompetitionResultDto { AthleteId = Nicol, Medal = "oro" }, new CompetitionResultDto { AthleteId = Juan, Medal = "participacion" } },
        });
        c.Db.AthleteAchievements.Single(a => a.AthleteId == Nicol).Category.Should().Be("BC3");
        c.Db.AthleteAchievements.Single(a => a.AthleteId == Juan).Category.Should().BeNull();
    }

    [Fact]
    public async Task La_sede_sale_del_catalogo_de_division_politica()
    {
        var c = Setup();
        var comp = await c.Service.SaveAsync(Coach, null, new SaveCompetitionDto
        {
            Name = "Copa Córdoba", Level = "regional", PlaceCode = "23001", StartDate = DateTime.UtcNow.Date.AddDays(15),
        });
        comp.Success.Should().BeTrue(comp.Message);
        comp.Data!.PlaceCode.Should().Be("23001");
        comp.Data.Location.Should().Contain("Montería");

        // Un código que no existe no se guarda; el texto escrito a mano de antes se conserva.
        var old = await c.Service.SaveAsync(Coach, null, new SaveCompetitionDto
        {
            Name = "Torneo viejo", Level = "local", PlaceCode = "XX999", Location = "Coliseo de Cereté", StartDate = DateTime.UtcNow.Date.AddDays(15),
        });
        old.Data!.PlaceCode.Should().BeNull();
        old.Data.Location.Should().Be("Coliseo de Cereté");
    }
}
