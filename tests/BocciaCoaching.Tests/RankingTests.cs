using BocciaCoaching.Data;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Services.Rankings;
using BocciaCoaching.Utils;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>Ranking mundial y por países: carga, vínculos, cambios de puesto y lo que ve cada quien.</summary>
public class RankingTests
{
    private static readonly Guid Admin = Guid.NewGuid();
    private static readonly Guid Coach = Guid.NewGuid();
    private static readonly Guid Mariana = Guid.NewGuid();
    private static readonly Guid Camila = Guid.NewGuid();

    private sealed record Ctx(ApplicationDbContext Db, Mock<INotifier> Notifier, AdminRankingService Back)
    {
        // Cada petición de la app usa un servicio nuevo.
        public RankingService App => new(Db);
    }

    private static Ctx Setup()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        void User(Guid id, string first, string last, Guid role, string? country, string? category, string? gender, string lang = "es")
        {
            db.Users.Add(new User
            {
                UserId = id, FirstName = first, LastName = last, Email = $"{first.ToLowerInvariant()}@x.com",
                CountryCode = country, Category = category, Gender = gender, Language = lang, CreatedAt = DateTime.UtcNow,
            });
            db.UserRoles.Add(new UserRol { Id = Guid.NewGuid(), UserId = id, RolId = role, DateCreation = DateTime.UtcNow });
        }
        User(Coach, "Oscar", "B", RoleIds.Coach, "CO", null, null);
        User(Mariana, "Mariana", "Ríos Duarte", RoleIds.Athlete, "CO", "BC3", "femenino", "en");
        User(Camila, "Camila", "Ibarra", RoleIds.Athlete, "CL", "BC3", null);
        var team = Guid.NewGuid();
        db.Teams.Add(new Team { TeamId = team, NameTeam = "Córdoba", CoachId = Coach, CreatedAt = DateTime.UtcNow });
        db.TeamsUsers.Add(new TeamUser { IdTeamUser = Guid.NewGuid(), TeamId = team, UserId = Mariana, Status = true, DateCreation = DateTime.UtcNow });
        db.SaveChanges();
        var notifier = new Mock<INotifier>();
        return new Ctx(db, notifier, new AdminRankingService(db, notifier.Object));
    }

    private static SaveRankingDto World(int month, params (int Pos, string Name, string Country)[] rows) => new()
    {
        Scope = "world", Event = "bc3", Branch = "femenina", RankingDate = new DateTime(2026, month, 1), Source = "World Boccia",
        Rows = rows.Select(r => new SaveRankingRowDto { Position = r.Pos, Name = r.Name, Country = r.Country, Points = 10 }).ToList(),
    };

    private static async Task<AdminRankingDetailDto> Create(Ctx c, SaveRankingDto dto)
    {
        var r = await c.Back.SaveAsync(Admin, null, dto);
        r.Success.Should().BeTrue(r.Message);
        return r.Data;
    }

    [Theory]
    [InlineData("POR", "PT")]
    [InlineData("GRE", "GR")]
    [InlineData("COL", "CO")]
    [InlineData("PRY", "PY")]
    [InlineData("Great Britain", "GB")]
    [InlineData("Brasil", "BR")]
    [InlineData("Brazil", "BR")]
    public void Reconoce_paises_como_vienen_en_las_listas(string text, string code)
        => RankingRules.Country(text)!.Code.Should().Be(code);

    [Fact]
    public void El_nombre_coincide_sin_importar_orden_ni_tildes()
    {
        RankingRules.SamePerson("RIOS Mariana", "Mariana Ríos Duarte").Should().BeTrue();
        RankingRules.SamePerson("Mariana", "Mariana Ríos").Should().BeFalse();
        RankingRules.SamePerson("Ana Ríos", "Mariana Ríos").Should().BeFalse();
    }

    [Fact]
    public async Task Sugiere_la_cuenta_pero_no_la_vincula_sola()
    {
        var c = Setup();
        var d = await Create(c, World(6, (1, "HAN Ji-woo", "KOR"), (2, "RIOS Mariana", "COL"), (3, "Alguien Más", "???")));
        d.LinkedCount.Should().Be(0);
        d.Entries[1].Suggestions.Should().ContainSingle(s => s.UserId == Mariana);
        d.Entries[2].CountryCode.Should().BeNull();
        d.Entries[2].CountryText.Should().Be("???");
    }

    [Fact]
    public async Task El_borrador_no_se_ve_y_al_publicar_avisa_en_su_idioma()
    {
        var c = Setup();
        var d = await Create(c, World(6, (1, "HAN Ji-woo", "KOR"), (5, "RIOS Mariana", "COL")));
        await c.Back.LinkAsync(d.PublicationId, d.Entries[1].EntryId, new LinkRankingEntryDto { UserId = Mariana });
        (await c.App.MineAsync(Mariana)).Data.World.Should().BeNull();

        (await c.Back.PublishAsync(Admin, d.PublicationId, new PublishRankingDto { Notify = true })).Success.Should().BeTrue();
        var mine = (await c.App.MineAsync(Mariana)).Data;
        mine.World!.Position.Should().Be(5);
        mine.World.Movement.Should().BeNull();
        mine.Missing.Should().BeEmpty();
        c.Notifier.Verify(n => n.NotifyAsync(Mariana, Admin, NotificationKinds.General, It.Is<string>(t => t.Contains("world ranking")),
            It.Is<string>(t => t.Contains("number 5 of 2")), d.PublicationId, It.IsAny<CancellationToken>(), AdminRankingService.Target), Times.Once);
    }

    [Fact]
    public async Task La_siguiente_publicacion_conserva_el_vinculo_y_calcula_el_cambio()
    {
        var c = Setup();
        var first = await Create(c, World(6, (1, "HAN Ji-woo", "KOR"), (2, "RIOS Mariana", "COL")));
        await c.Back.LinkAsync(first.PublicationId, first.Entries[1].EntryId, new LinkRankingEntryDto { UserId = Mariana });
        await c.Back.PublishAsync(Admin, first.PublicationId, new PublishRankingDto());
        var second = await Create(c, World(9, (1, "Mariana Rios", "Colombia"), (2, "Ji-woo Han", "KOR"), (3, "Nueva Persona", "FRA")));
        second.Entries[0].Linked!.UserId.Should().Be(Mariana);
        await c.Back.PublishAsync(Admin, second.PublicationId, new PublishRankingDto());

        var board = (await c.App.BoardAsync(Mariana, true, "world", "bc3", "femenina")).Data;
        board.Entries.Select(e => e.Movement).Should().Equal(1, -1, null);
        board.Entries[2].IsNew.Should().BeTrue();
        board.Entries[0].Mine.Should().BeTrue();
        board.CanClaim.Should().BeFalse();
        // Una fecha repetida de la misma lista no se acepta.
        (await c.Back.SaveAsync(Admin, null, World(9, (1, "Otra Persona", "KOR")))).Success.Should().BeFalse();
    }

    [Fact]
    public async Task Sin_lista_propia_el_pais_sale_del_mundial_y_la_propia_tiene_prioridad()
    {
        var c = Setup();
        var w = await Create(c, World(6, (1, "HAN Ji-woo", "KOR"), (4, "Valentina Cuesta", "COL"), (9, "RIOS Mariana", "COL"), (9, "Paola Mejía", "COL")));
        await c.Back.LinkAsync(w.PublicationId, w.Entries.Single(e => e.Name.StartsWith("RIOS")).EntryId, new LinkRankingEntryDto { UserId = Mariana });
        await c.Back.PublishAsync(Admin, w.PublicationId, new PublishRankingDto());
        var board = (await c.App.BoardAsync(Mariana, true, "country", "bc3", "femenina")).Data;
        board.FromWorld.Should().BeTrue();
        board.Entries.Select(e => e.Position).Should().Equal(1, 2, 2);

        var own = await Create(c, new SaveRankingDto
        {
            Scope = "country", Country = "CO", Event = "bc3", Branch = "femenina", RankingDate = new DateTime(2026, 5, 1), Source = "Federación",
            Rows = new() { new() { Position = 1, Name = "Mariana Ríos", Region = "Córdoba", Points = 212 } },
        });
        await c.Back.LinkAsync(own.PublicationId, own.Entries[0].EntryId, new LinkRankingEntryDto { UserId = Mariana });
        await c.Back.PublishAsync(Admin, own.PublicationId, new PublishRankingDto());
        var mine = (await c.App.MineAsync(Mariana)).Data;
        mine.Country!.FromWorld.Should().BeFalse();
        mine.Country.Position.Should().Be(1);
        mine.World!.Position.Should().Be(9);

        var countries = (await c.Back.CountriesAsync()).Data;
        countries.Single(x => x.Code == "CO").Origin.Should().Be("own");
        countries.Single(x => x.Code == "KR").Origin.Should().Be("world");
        countries.Single(x => x.Code == "CL").Origin.Should().Be("none");
    }

    [Fact]
    public async Task El_entrenador_ve_los_puestos_de_sus_atletas()
    {
        var c = Setup();
        var w = await Create(c, World(6, (3, "RIOS Mariana", "COL"), (4, "Camila Ibarra", "CHI")));
        await c.Back.LinkAsync(w.PublicationId, w.Entries[0].EntryId, new LinkRankingEntryDto { UserId = Mariana });
        await c.Back.LinkAsync(w.PublicationId, w.Entries[1].EntryId, new LinkRankingEntryDto { UserId = Camila });
        await c.Back.PublishAsync(Admin, w.PublicationId, new PublishRankingDto());
        var mine = (await c.App.MyAthletesAsync(Coach, "world")).Data;
        mine.Should().ContainSingle().Which.AthleteId.Should().Be(Mariana);
        (await c.App.MyAthletesAsync(Coach, "country")).Data.Single().Spot.Position.Should().Be(1);
        (await c.App.BoardAsync(Coach, false, "world", "bc3", "femenina")).Data.Entries.Count(e => e.MyAthlete).Should().Be(1);
        // Una atleta no obtiene los de su equipo.
        (await c.App.MyAthletesAsync(Mariana, "world")).Data.Should().BeEmpty();
    }

    [Fact]
    public async Task Avisa_que_esta_en_la_lista_y_el_back_office_confirma()
    {
        var c = Setup();
        var w = await Create(c, World(6, (3, "M. Rios", "COL"), (4, "Otra Persona", "COL")));
        var entry = w.Entries[0].EntryId;
        (await c.App.ClaimAsync(Mariana, entry)).Success.Should().BeFalse("el borrador no es visible");
        await c.Back.PublishAsync(Admin, w.PublicationId, new PublishRankingDto());
        (await c.App.ClaimAsync(Coach, entry)).Success.Should().BeFalse("solo atletas");
        (await c.App.ClaimAsync(Mariana, w.Entries[1].EntryId)).Success.Should().BeTrue();
        (await c.App.ClaimAsync(Mariana, entry)).Success.Should().BeTrue();
        (await c.App.BoardAsync(Mariana, true, "world", "bc3", "femenina")).Data.ClaimPending.Should().BeTrue();

        var claim = (await c.Back.ClaimsAsync()).Data.Should().ContainSingle("el segundo aviso reemplaza al primero").Subject;
        claim.EntryId.Should().Be(entry);
        (await c.Back.ResolveClaimAsync(claim.ClaimId, new ResolveRankingClaimDto { Accept = true })).Success.Should().BeTrue();
        (await c.App.MineAsync(Mariana)).Data.World!.Position.Should().Be(3);
        (await c.Back.ClaimsAsync()).Data.Should().BeEmpty();
    }

    [Fact]
    public async Task Perfil_incompleto_dice_que_falta_y_equipos_resalta_el_pais()
    {
        var c = Setup();
        (await c.App.MineAsync(Camila)).Data.Missing.Should().Equal("gender");
        var t = await Create(c, new SaveRankingDto
        {
            Scope = "world", Event = "equipos", RankingDate = new DateTime(2026, 6, 1), Source = "World Boccia",
            Rows = new() { new() { Position = 1, Country = "KOR" }, new() { Position = 2, Country = "CHI" } },
        });
        await c.Back.PublishAsync(Admin, t.PublicationId, new PublishRankingDto());
        var board = (await c.App.BoardAsync(Camila, true, "world", "equipos", null)).Data;
        board.Entries.Single(e => e.Mine).Name.Should().Be("Chile");
        board.CanClaim.Should().BeFalse();
    }

    private const string WorldJson = """
        {"id":80,"name":"2026 - 31st December","date":"2026-11-30T15:13:36.73Z","published":"2026-11-30T20:07:58Z","updated":"2026-12-08T14:55:39.58Z",
         "grouped":[
          {"key":"BC3 Individuals","value":[
            {"name":"Ye Jin Choi","license":"1","country":"South Korea","ioc":"KOR","total":153,"classification":3,"gender":2,"points":[],"position":1},
            {"name":"Mariana Rios","license":"2","country":"Colombia","ioc":"COL","total":22.5,"classification":3,"gender":2,"points":[],"position":27},
            {"name":"Daniel Michel","license":"3","country":"Australia","ioc":"AUS","total":131,"classification":3,"gender":1,"points":[],"position":1},
            {"name":"Alguien De Kosovo","license":"4","country":"Kosovo","ioc":"KOS","total":1,"classification":3,"gender":1,"points":[],"position":2}]},
          {"key":"Teams","value":[{"name":"Greece","license":"5","country":"Greece","ioc":"GRE","total":10,"classification":7,"gender":0,"points":[],"position":1}]},
          {"key":"Otra","value":[{"name":"X","country":"Peru","ioc":"PER","total":1,"classification":99,"gender":0,"position":1}]}]}
        """;

    [Fact]
    public async Task Trae_el_mundial_de_World_Boccia_en_borrador_sin_repetirlo_y_lo_publica_junto()
    {
        var c = Setup();
        var client = new Mock<IWorldBocciaClient>();
        client.Setup(x => x.CurrentAsync(It.IsAny<CancellationToken>())).ReturnsAsync(() =>
            System.Text.Json.JsonSerializer.Deserialize<WorldBocciaRanking>(WorldJson, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)));
        var service = new WorldBocciaImportService(c.Db, client.Object, c.Back, Microsoft.Extensions.Logging.Abstractions.NullLogger<WorldBocciaImportService>.Instance);

        var first = await service.ImportAsync(Admin);
        first.Success.Should().BeTrue(first.Message);
        first.Data.RankingDate.Should().Be(new DateTime(2026, 12, 8));
        first.Data.Lists.Select(l => $"{l.Event}/{l.Branch}/{l.Result}").Should().BeEquivalentTo("bc3/femenina/created", "bc3/masculina/created", "equipos/unica/created");
        first.Data.Drafts.Should().Be(3);
        (await c.App.BoardAsync(Mariana, true, "world", "bc3", "femenina")).Data.RankingDate.Should().BeNull("sigue en borrador");

        var again = await service.ImportAsync(Admin);
        again.Data.Lists.Should().OnlyContain(l => l.Result == "exists");
        c.Db.RankingPublications.Count().Should().Be(3);

        (await service.PublishAsync(Admin, new PublishWorldRankingDto { RankingDate = new DateTime(2026, 12, 8) })).Data.Should().Be(3);
        var board = (await c.App.BoardAsync(Mariana, true, "world", "bc3", "femenina")).Data;
        board.Entries.Select(e => e.Position).Should().Equal(1, 27);
        (await c.App.BoardAsync(Mariana, true, "world", "bc3", "masculina")).Data.Entries[1].CountryName.Should().Be("Kosovo");
        (await c.App.BoardAsync(Mariana, true, "world", "equipos", null)).Data.Entries[0].Name.Should().Be("Grecia");
    }

    [Fact]
    public async Task Si_World_Boccia_no_responde_lo_dice_y_no_guarda_nada()
    {
        var c = Setup();
        var client = new Mock<IWorldBocciaClient>();
        client.Setup(x => x.CurrentAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new HttpRequestException("503"));
        var service = new WorldBocciaImportService(c.Db, client.Object, c.Back, Microsoft.Extensions.Logging.Abstractions.NullLogger<WorldBocciaImportService>.Instance);
        (await service.ImportAsync(Admin)).Success.Should().BeFalse();
        c.Db.RankingPublications.Should().BeEmpty();
    }
}
