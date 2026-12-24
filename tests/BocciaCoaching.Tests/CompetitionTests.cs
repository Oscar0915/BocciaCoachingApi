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

    private static SaveCompetitionEntryDto Individual(string first, string last, string delegation, int? position, Guid? user = null, string ev = "bc3", string branch = "unica") => new()
    {
        Event = ev, Branch = branch, Delegation = delegation, Position = position,
        Members = { new SaveEntryMemberDto { UserId = user, FirstName = first, LastName = last } },
    };

    private static async Task<Guid> NuevaAsync(Ctx c) => (await c.Service.SaveAsync(Coach, null, new SaveCompetitionDto
    {
        Name = "Nacional", Level = "nacional", StartDate = DateTime.UtcNow.Date.AddDays(-3),
    })).Data!.CompetitionId;

    [Fact]
    public async Task Los_participantes_de_otras_delegaciones_no_reciben_palmares()
    {
        var c = Setup();
        var id = await NuevaAsync(c);
        await c.Service.ConvokeAsync(Coach, id, new ConvokeAthletesDto { AthleteIds = { Nicol } });
        (await c.Service.SaveEntryAsync(Coach, id, null, Individual("Sara", "X", "Antioquia", 1, Ajena))).Success.Should().BeTrue();
        (await c.Service.SaveEntryAsync(Coach, id, null, Individual("Nicol", "X", "Córdoba", 2, Nicol))).Success.Should().BeTrue();
        (await c.Service.SaveEntryAsync(Coach, id, null, Individual("Pedro", "Sin Cuenta", "Bogotá", 3))).Success.Should().BeTrue();

        // Antes de guardar los resultados, el atleta no ve la tabla.
        (await c.Service.BoardAsync(Nicol, id)).Success.Should().BeFalse();

        var done = await c.Service.PublishEntriesAsync(Coach, id);
        done.Success.Should().BeTrue(done.Message);
        done.Data!.Competition.Status.Should().Be("done");
        done.Data.Competition.ResultsPending.Should().BeFalse();
        done.Data.Entries.Select(e => e.Mine).Should().Equal(false, true, false);

        var logro = await c.Db.AthleteAchievements.SingleAsync();
        logro.AthleteId.Should().Be(Nicol);
        logro.Medal.Should().Be("plata");
        logro.Category.Should().Be("BC3");
        logro.Modality.Should().Be("individual");

        // El convocado ve la tabla sin los identificadores de los demás; Sara, que no fue convocada, no.
        var vista = await c.Service.BoardAsync(Nicol, id);
        vista.Success.Should().BeTrue(vista.Message);
        vista.Data!.CanEdit.Should().BeFalse();
        vista.Data.Entries.SelectMany(e => e.Members).Should().OnlyContain(m => m.UserId == null);
        (await c.Service.BoardAsync(Ajena, id)).Success.Should().BeFalse();
        (await c.Service.SaveEntryAsync(OtherCoach, id, null, Individual("Otro", "X", "Valle", 4))).Success.Should().BeFalse();
    }

    [Fact]
    public async Task Individual_y_pareja_son_dos_logros_y_corregir_no_duplica()
    {
        var c = Setup();
        var id = await NuevaAsync(c);
        await c.Service.ConvokeAsync(Coach, id, new ConvokeAthletesDto { AthleteIds = { Nicol } });
        await c.Service.SaveEntryAsync(Coach, id, null, Individual("Nicol", "X", "Córdoba", 5, Nicol));
        // Juan es del entrenador, pero no lo convocó: al competir queda en la competencia.
        (await c.Service.SaveEntryAsync(Coach, id, null, new SaveCompetitionEntryDto
        {
            Event = "parejas_bc3", Delegation = "Córdoba", Position = 1,
            Members =
            {
                new SaveEntryMemberDto { UserId = Nicol, FirstName = "Nicol", LastName = "X" },
                new SaveEntryMemberDto { UserId = Juan, FirstName = "Juan", LastName = "X" },
            },
        })).Success.Should().BeTrue();
        await c.Service.PublishEntriesAsync(Coach, id);
        (await c.Db.AthleteAchievements.CountAsync(a => a.AthleteId == Nicol)).Should().Be(2);
        (await c.Db.AthleteAchievements.SingleAsync(a => a.AthleteId == Juan)).Modality.Should().Be("parejas");
        (await c.Service.MineAsync(Nicol)).Data![0].Medal.Should().Be("oro");
        (await c.Service.MineAsync(Juan)).Data.Should().HaveCount(1);

        // Corregir el puesto actualiza el logro y solo avisa a quien le cambió.
        c.Notifier.Invocations.Clear();
        var board = (await c.Service.BoardAsync(Coach, id)).Data!;
        var single = board.Entries.Single(e => e.Event == "bc3");
        await c.Service.SaveEntryAsync(Coach, id, single.EntryId, Individual("Nicol", "X", "Córdoba", 4, Nicol));
        (await c.Service.PublishEntriesAsync(Coach, id)).Success.Should().BeTrue();
        (await c.Db.AthleteAchievements.CountAsync()).Should().Be(3);
        c.Notifier.Invocations.Should().HaveCount(1);

        // Quitar la pareja borra sus logros y deja el individual como mejor resultado.
        var pair = board.Entries.Single(e => e.Event == "parejas_bc3");
        (await c.Service.RemoveEntryAsync(Coach, id, pair.EntryId)).Data!.Competition.ResultsPending.Should().BeTrue();
        (await c.Db.AthleteAchievements.SingleAsync()).AthleteId.Should().Be(Nicol);
        (await c.Service.MineAsync(Nicol)).Data![0].Position.Should().Be(4);
    }

    [Fact]
    public async Task Un_resultado_anterior_a_la_tabla_se_reutiliza()
    {
        var c = Setup();
        var id = await NuevaAsync(c);
        await c.Service.ConvokeAsync(Coach, id, new ConvokeAthletesDto { AthleteIds = { Nicol } });
        var viejo = new SaveCompetitionResultsDto { Results = { new CompetitionResultDto { AthleteId = Nicol, Medal = "oro", Position = 1 } } };
        await c.Service.SaveResultsAsync(Coach, id, viejo);
        await c.Service.SaveEntryAsync(Coach, id, null, Individual("Nicol", "X", "Córdoba", 2, Nicol));
        await c.Service.PublishEntriesAsync(Coach, id);
        (await c.Db.AthleteAchievements.SingleAsync()).Medal.Should().Be("plata");
        // Una app sin actualizar ya no puede pisar la tabla.
        (await c.Service.SaveResultsAsync(Coach, id, viejo)).Success.Should().BeFalse();
    }

    [Fact]
    public async Task Valida_puestos_repetidos_personas_y_tamano()
    {
        var c = Setup();
        var id = await NuevaAsync(c);
        (await c.Service.SaveEntryAsync(Coach, id, null, Individual("Nicol", "X", "Córdoba", 1, Nicol, branch: "femenina"))).Success.Should().BeTrue();
        (await c.Service.SaveEntryAsync(Coach, id, null, Individual("Nicol", "X", "Córdoba", 7, Nicol, branch: "femenina"))).Success.Should().BeFalse();
        (await c.Service.SaveEntryAsync(Coach, id, null, Individual("Ana", "Gil", "Valle", 1, branch: "femenina"))).Success.Should().BeFalse();
        // El primer puesto de la otra rama es aparte, y del 4.º en adelante puede haber empates.
        (await c.Service.SaveEntryAsync(Coach, id, null, Individual("Juan", "X", "Córdoba", 1, Juan, branch: "masculina"))).Success.Should().BeTrue();
        (await c.Service.SaveEntryAsync(Coach, id, null, Individual("Ana", "Gil", "Valle", 5, branch: "femenina"))).Success.Should().BeTrue();
        (await c.Service.SaveEntryAsync(Coach, id, null, Individual("Eva", "Paz", "Tolima", 5, branch: "femenina"))).Success.Should().BeTrue();
        (await c.Service.SaveEntryAsync(Coach, id, null, Individual("Eva", "Paz", "Tolima", 1, ev: "equipos"))).Success.Should().BeFalse();
        (await c.Service.SaveEntryAsync(Coach, id, null, Individual("Eva", "", "Tolima", 6))).Success.Should().BeFalse();
        (await c.Service.SaveEntryAsync(Coach, id, null, Individual("Eva", "Paz", " ", 6))).Success.Should().BeFalse();
        // Un entrenador no es atleta: no se puede enlazar su cuenta.
        (await c.Service.SaveEntryAsync(Coach, id, null, Individual("Pedro", "X", "Valle", 6, OtherCoach))).Success.Should().BeFalse();
    }

    [Fact]
    public async Task Las_sugerencias_respetan_bloqueos_y_no_repiten()
    {
        var c = Setup();
        var id = await NuevaAsync(c);
        (await c.Service.SuggestParticipantsAsync(Coach, id, "Sar", "bc3")).Data!.Single().UserId.Should().Be(Ajena);
        // Sin texto, los propios; los que ya están en la categoría no se repiten.
        (await c.Service.SuggestParticipantsAsync(Coach, id, "", "bc3")).Data!.Select(s => s.UserId).Should().BeEquivalentTo(new[] { Nicol, Juan });
        await c.Service.SaveEntryAsync(Coach, id, null, Individual("Nicol", "X", "Córdoba", 1, Nicol));
        (await c.Service.SuggestParticipantsAsync(Coach, id, "", "bc3")).Data!.Single().UserId.Should().Be(Juan);
        // Los entrenadores no salen, y quien bloqueó al entrenador tampoco.
        (await c.Service.SuggestParticipantsAsync(Coach, id, "Pedro", "bc3")).Data.Should().BeEmpty();
        c.Db.UserBlocks.Add(new UserBlock { UserBlockId = Guid.NewGuid(), BlockerId = Ajena, BlockedId = Coach, CreatedAt = DateTime.UtcNow });
        c.Db.SaveChanges();
        (await c.Service.SuggestParticipantsAsync(Coach, id, "Sar", "bc3")).Data.Should().BeEmpty();
        (await c.Service.SuggestParticipantsAsync(OtherCoach, id, "Nic", "bc3")).Success.Should().BeFalse();
    }

    [Theory]
    [InlineData("Juan", "Pérez", "Juan Carlos", "Pérez Gómez", true)]
    [InlineData("juan", "perez", "Juan", "Pérez", true)]
    [InlineData("María", "de la Cruz", "María José", "Cruz Díaz", true)]
    [InlineData("Juan", "Pérez", "Juana", "Pérez", false)]
    [InlineData("Juan", "Pérez", "Juan", "Gómez", false)]
    [InlineData("Juan Pablo", "Pérez", "Juan", "Pérez", false)]
    public void Coincidencia_por_nombre(string first, string last, string accFirst, string accLast, bool expected)
        => CompetitionService.NameMatches(first, last, accFirst, accLast).Should().Be(expected);

    [Fact]
    public async Task Convocado_sin_cuenta_se_une_solo_al_registrarse_con_su_correo()
    {
        var c = Setup();
        var comp = (await c.Service.SaveAsync(Coach, null, new SaveCompetitionDto
        {
            Name = "Copa Departamental", Level = "regional", StartDate = DateTime.UtcNow.Date.AddDays(40),
        })).Data!;
        var added = await c.Service.AddGuestAsync(Coach, comp.CompetitionId, new SaveCompetitionGuestDto
        {
            FirstName = "Laura", LastName = "Gómez Ruiz", Category = "bc2", Email = "Laura.Gomez@Correo.com",
        });
        added.Success.Should().BeTrue(added.Message);
        added.Data!.Guests.Should().ContainSingle(g => g.Email == "laura.gomez@correo.com" && g.Category == "BC2");
        (await c.Service.AddGuestAsync(Coach, comp.CompetitionId, new SaveCompetitionGuestDto { FirstName = "laura", LastName = "gomez ruiz" }))
            .Success.Should().BeFalse("ya está en la convocatoria");
        (await c.Service.AddGuestAsync(OtherCoach, comp.CompetitionId, new SaveCompetitionGuestDto { FirstName = "Ana", LastName = "Paz" }))
            .Success.Should().BeFalse("no gestiona la competencia");
        (await c.Service.AddGuestAsync(Coach, comp.CompetitionId, new SaveCompetitionGuestDto { FirstName = "Ana", LastName = "Paz", Email = "juan@x.com" }))
            .Success.Should().BeFalse("ese correo ya tiene cuenta");

        // Crea su cuenta con ese correo.
        var laura = Guid.NewGuid();
        c.Db.Users.Add(new User { UserId = laura, FirstName = "Laura", LastName = "Gómez Ruiz", Email = "laura.gomez@correo.com", CreatedAt = DateTime.UtcNow });
        c.Db.UserRoles.Add(new UserRol { Id = Guid.NewGuid(), UserId = laura, RolId = RoleIds.Athlete, DateCreation = DateTime.UtcNow });
        c.Db.SaveChanges();
        await c.Service.OnAccountCreatedAsync("laura.gomez@correo.com");

        c.Db.CompetitionAthletes.Should().ContainSingle(a => a.CompetitionId == comp.CompetitionId && a.AthleteId == laura);
        var list = (await c.Service.ListAsync(Coach, null)).Data!.Single();
        list.Guests.Should().BeEmpty();
        list.Athletes.Should().ContainSingle(a => a.AthleteId == laura);
        c.Notifier.Verify(n => n.NotifyAsync(laura, Coach, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
            comp.CompetitionId, It.IsAny<CancellationToken>(), It.IsAny<string?>()), Times.Once);
        c.Notifier.Verify(n => n.NotifyAsync(Coach, laura, It.IsAny<string>(), "Laura Gómez Ruiz ya tiene cuenta", It.IsAny<string>(),
            comp.CompetitionId, It.IsAny<CancellationToken>(), It.IsAny<string?>()), Times.Once);
    }

    [Fact]
    public async Task Por_nombre_se_sugiere_y_al_confirmar_el_puesto_pasa_al_palmares()
    {
        var c = Setup();
        var comp = (await c.Service.SaveAsync(Coach, null, new SaveCompetitionDto
        {
            Name = "Juegos Departamentales", Level = "regional", StartDate = DateTime.UtcNow.Date.AddDays(-30),
        })).Data!;
        // En la tabla se escribió a mano a «Andrés Mejia» (sin cuenta) y se guardaron los resultados.
        var entry = await c.Service.SaveEntryAsync(Coach, comp.CompetitionId, null, new SaveCompetitionEntryDto
        {
            Event = "bc1", Branch = "masculina", Delegation = "Córdoba", Position = 3,
            Members = { new SaveEntryMemberDto { FirstName = "Andrés", LastName = "Mejia" } },
        });
        entry.Success.Should().BeTrue(entry.Message);
        (await c.Service.AddGuestAsync(Coach, (await c.Service.SaveAsync(Coach, null, new SaveCompetitionDto
        {
            Name = "Copa futura", Level = "local", StartDate = DateTime.UtcNow.Date.AddDays(10),
        })).Data!.CompetitionId, new SaveCompetitionGuestDto { FirstName = "Andrés", LastName = "Mejia", Category = "BC1" })).Success.Should().BeTrue();
        (await c.Service.PublishEntriesAsync(Coach, comp.CompetitionId)).Success.Should().BeTrue();

        // Crea su cuenta (con otro correo) y entra al equipo del entrenador.
        var andres = Guid.NewGuid();
        c.Db.Users.Add(new User { UserId = andres, FirstName = "Andrés Felipe", LastName = "Mejia Torres", Category = "BC1", Email = "afm@correo.com", CreatedAt = DateTime.UtcNow });
        c.Db.UserRoles.Add(new UserRol { Id = Guid.NewGuid(), UserId = andres, RolId = RoleIds.Athlete, DateCreation = DateTime.UtcNow });
        c.Db.TeamsUsers.Add(new TeamUser { IdTeamUser = Guid.NewGuid(), TeamId = c.Db.Teams.Single(t => t.CoachId == Coach).TeamId, UserId = andres, Status = true, DateCreation = DateTime.UtcNow });
        c.Db.SaveChanges();
        await c.Service.OnAccountCreatedAsync("afm@correo.com");

        // No se une solo: queda la sugerencia y el aviso al entrenador.
        c.Db.CompetitionEntryMembers.Single().LinkedUserId.Should().BeNull();
        c.Notifier.Verify(n => n.NotifyAsync(Coach, andres, It.IsAny<string>(), "Andrés Mejia podría tener cuenta", It.IsAny<string>(),
            comp.CompetitionId, It.IsAny<CancellationToken>(), It.IsAny<string?>()), Times.Once);
        var matches = (await c.Service.MatchesAsync(Coach, comp.CompetitionId)).Data!;
        var m = matches.Should().ContainSingle().Subject;
        m.SourceKind.Should().Be("member");
        m.Position.Should().Be(3);
        m.SameCategory.Should().BeTrue();
        m.CandidateFirstName.Should().Be("Andrés Felipe");
        (await c.Service.ListAsync(OtherCoach, null)).Data!.Should().BeEmpty();
        (await c.Service.MatchesAsync(OtherCoach, comp.CompetitionId)).Success.Should().BeFalse();

        var linked = await c.Service.DecideMatchAsync(Coach, comp.CompetitionId, m.MatchId, true);
        linked.Success.Should().BeTrue(linked.Message);
        linked.Data.Should().BeEmpty();
        c.Db.CompetitionEntryMembers.Single().LinkedUserId.Should().Be(andres);
        c.Db.AthleteAchievements.Should().ContainSingle(a => a.AthleteId == andres && a.Position == 3 && a.Category == "BC1");

        // En la otra competencia era un convocado sin cuenta: «No es» y no vuelve a aparecer.
        var future = c.Db.Competitions.Single(x => x.Name == "Copa futura").CompetitionId;
        var other = (await c.Service.MatchesAsync(Coach, future)).Data!.Should().ContainSingle().Subject;
        other.SourceKind.Should().Be("guest");
        (await c.Service.DecideMatchAsync(Coach, future, other.MatchId, false)).Data.Should().BeEmpty();
        (await c.Service.MatchesAsync(Coach, future)).Data.Should().BeEmpty();
        c.Db.CompetitionGuests.Single().LinkedUserId.Should().BeNull();
    }
}
