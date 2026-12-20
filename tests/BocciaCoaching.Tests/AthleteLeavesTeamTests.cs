using System.Security.Claims;
using BocciaCoaching.Data;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Interfaces;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Services.Planning;
using BocciaCoaching.Services.Statistics;
using BocciaCoaching.Services.TeamMembers;
using BocciaCoaching.Utils;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>
/// Un deportista sale de un equipo: sus evaluaciones se conservan, las ve su nuevo entrenador
/// y el equipo que dejó ya no lo ve.
/// </summary>
public class AthleteLeavesTeamTests
{
    private static readonly Guid Ana = Guid.NewGuid();      // deportista
    private static readonly Guid Pedro = Guid.NewGuid();    // otro deportista del club
    private static readonly Guid Oscar = Guid.NewGuid();    // entrenador del club
    private static readonly Guid Laura = Guid.NewGuid();    // entrenadora del equipo nuevo
    private static readonly Guid Club = Guid.NewGuid();
    private static readonly Guid Nuevo = Guid.NewGuid();

    private sealed record Ctx(ApplicationDbContext Db, TeamAthletesService Teams, AthleteEvaluationHistoryService History, AccessGuard Guard, Guid Eval);

    private static Ctx Create()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        foreach (var (id, name, role) in new[]
                 {
                     (Ana, "Ana", RoleIds.Athlete), (Pedro, "Pedro", RoleIds.Athlete),
                     (Oscar, "Oscar", RoleIds.Coach), (Laura, "Laura", RoleIds.Coach),
                 })
        {
            db.Users.Add(new User { UserId = id, FirstName = name, LastName = "X", Email = $"{name}@x.com", CreatedAt = DateTime.UtcNow });
            db.UserRoles.Add(new UserRol { Id = Guid.NewGuid(), UserId = id, RolId = role, DateCreation = DateTime.UtcNow });
        }
        db.Teams.Add(new Team { TeamId = Club, CoachId = Oscar, NameTeam = "Club", Status = true });
        db.Teams.Add(new Team { TeamId = Nuevo, CoachId = Laura, NameTeam = "Selección", Status = true });
        db.TeamsUsers.Add(new TeamUser { IdTeamUser = Guid.NewGuid(), TeamId = Club, UserId = Ana, Status = true });
        db.TeamsUsers.Add(new TeamUser { IdTeamUser = Guid.NewGuid(), TeamId = Club, UserId = Pedro, Status = true });

        var eval = new AssessStrength { AssessStrengthId = Guid.NewGuid(), TeamId = Club, CoachId = Oscar, EvaluationDate = new DateTime(2026, 12, 1), CreatedAt = DateTime.UtcNow };
        db.AssessStrengths.Add(eval);
        db.AthletesToEvaluated.Add(new AthletesToEvaluated { AthletesToEvaluatedId = Guid.NewGuid(), AssessStrengthId = eval.AssessStrengthId, AthleteId = Ana, CoachId = Oscar });
        db.AthletesToEvaluated.Add(new AthletesToEvaluated { AthletesToEvaluatedId = Guid.NewGuid(), AssessStrengthId = eval.AssessStrengthId, AthleteId = Pedro, CoachId = Oscar });
        var order = 1;
        foreach (var (who, score) in new[] { (Ana, 5m), (Ana, 3m), (Pedro, 2m) })
            db.EvaluationDetailStrengths.Add(new EvaluationDetailStrength
            {
                EvaluationDetailStrengthId = Guid.NewGuid(), AssessStrengthId = eval.AssessStrengthId, AthleteId = who,
                ThrowOrder = order++, BoxNumber = 3, ScoreObtained = score, Status = true, CreatedAt = DateTime.UtcNow,
            });
        db.SaveChanges();
        return new Ctx(db, new TeamAthletesService(db, Mock.Of<INotifier>()), new AthleteEvaluationHistoryService(db), new AccessGuard(db), eval.AssessStrengthId);
    }

    private static ClaimsPrincipal As(Guid id) =>
        new(new ClaimsIdentity(new[] { new Claim("sub", id.ToString()) }, "test"));

    [Fact]
    public async Task SoloElAtletaOSusEntrenadoresLoSacan()
    {
        var c = Create();
        (await c.Teams.RemoveAsync(Pedro, Club, Ana)).Status.Should().Be(ResultStatus.Forbidden);
        (await c.Teams.RemoveAsync(Laura, Club, Ana)).Status.Should().Be(ResultStatus.Forbidden);
        (await c.Teams.RemoveAsync(Oscar, Club, Oscar)).Status.Should().Be(ResultStatus.NotFound);
        (await c.Teams.MyTeamsAsync(Ana)).Data.Single().CoachName.Should().Be("Oscar X");
        (await c.Teams.RemoveAsync(Ana, Club, Ana)).Status.Should().Be(ResultStatus.Ok);
        (await c.Teams.RemoveAsync(Ana, Club, Ana)).Status.Should().Be(ResultStatus.NotFound);
        (await c.Teams.MyTeamsAsync(Ana)).Data.Should().BeEmpty();
    }

    [Fact]
    public async Task AlSalir_LasEvaluacionesSeConservan_YElEquipoAnteriorYaNoLaVe()
    {
        var c = Create();
        await c.Teams.RemoveAsync(Oscar, Club, Ana);

        // Nada se borra.
        c.Db.EvaluationDetailStrengths.Count(d => d.AthleteId == Ana).Should().Be(2);
        c.Db.TeamsUsers.IgnoreQueryFilters().Count(tu => tu.UserId == Ana).Should().Be(1);
        // Ya no es miembro: el entrenador anterior no la ve.
        c.Db.TeamsUsers.Count(tu => tu.TeamId == Club).Should().Be(1);
        (await c.Guard.CanViewAthleteAsync(As(Oscar), Ana)).Should().BeFalse();
        (await c.History.ListAsync(Oscar, Ana)).Status.Should().Be(ResultStatus.Forbidden);
        // En la evaluación del equipo ya no aparecen sus resultados.
        (await c.Guard.HiddenAthletesAsync(As(Oscar), EvaluationKind.Strength, c.Eval)).Should().BeEquivalentTo(new[] { Ana });
        // Ella sí puede abrirla, pero solo ve lo suyo.
        (await c.Guard.CanViewEvaluationAsync(As(Ana), EvaluationKind.Strength, c.Eval)).Should().BeTrue();
        (await c.Guard.HiddenAthletesAsync(As(Ana), EvaluationKind.Strength, c.Eval)).Should().BeEquivalentTo(new[] { Pedro });
    }

    [Fact]
    public async Task ElNuevoEntrenador_VeTodoElHistorial_SoloSusLanzamientos()
    {
        var c = Create();
        await c.Teams.RemoveAsync(Ana, Club, Ana);
        (await c.History.ListAsync(Laura, Ana)).Status.Should().Be(ResultStatus.Forbidden); // todavía no la entrena

        c.Db.TeamsUsers.Add(new TeamUser { IdTeamUser = Guid.NewGuid(), TeamId = Nuevo, UserId = Ana, Status = true });
        c.Db.SaveChanges();
        var h = (await c.History.ListAsync(Laura, Ana)).Data;
        var e = h.Evaluations.Single();
        e.FromOtherTeam.Should().BeTrue();
        e.TeamName.Should().Be("Club");
        e.Throws.Should().Be(2);
        e.Points.Should().Be(8);

        var d = (await c.History.DetailAsync(Laura, Ana, "strength", c.Eval)).Data;
        d.Throws.Should().HaveCount(2);
        (await c.History.ListAsync(Ana, Ana)).Data.Evaluations.Should().ContainSingle(x => !x.FromOtherTeam);
    }

    [Fact]
    public async Task SiVuelveAlEquipo_SeReactiva()
    {
        var c = Create();
        await c.Teams.RemoveAsync(Ana, Club, Ana);
        await new BocciaCoaching.Repositories.Teams.TeamRepository(c.Db).AddTeamMemberAsync(Club, Ana);
        c.Db.TeamsUsers.IgnoreQueryFilters().Count(tu => tu.UserId == Ana && tu.TeamId == Club).Should().Be(1);
        (await c.Guard.CanViewAthleteAsync(As(Oscar), Ana)).Should().BeTrue();
        (await c.Guard.HiddenAthletesAsync(As(Oscar), EvaluationKind.Strength, c.Eval)).Should().BeEmpty();
    }

    [Fact]
    public async Task LaPlanificacionLoAcompana_YQuedaComoHistorial()
    {
        var c = Create();
        var macro = new Macrocycle { AthleteId = Ana, AthleteName = "Ana X", Name = "Temporada", CoachId = Oscar, TeamId = Club,
            StartDate = new DateTime(2026, 1, 1), EndDate = new DateTime(2026, 12, 31), CreatedAt = DateTime.UtcNow };
        c.Db.Macrocycles.Add(macro);
        c.Db.SaveChanges();
        var collab = new MacrocycleCollabService(c.Db, Mock.Of<IMacrocycleService>(), Mock.Of<INotifier>(), new MacroChatSignal());
        (await collab.CanViewAsync(Oscar, macro.MacrocycleId)).Should().BeTrue();
        (await collab.DenyEditAsync(Oscar, macro.MacrocycleId)).Should().BeNull();

        await c.Teams.RemoveAsync(Ana, Club, Ana);
        c.Db.TeamsUsers.Add(new TeamUser { IdTeamUser = Guid.NewGuid(), TeamId = Nuevo, UserId = Ana, Status = true });
        c.Db.SaveChanges();

        // Nada se borra; el entrenador anterior ya no la ve; la nueva sí, como historial.
        c.Db.Macrocycles.Count().Should().Be(1);
        (await collab.CanViewAsync(Oscar, macro.MacrocycleId)).Should().BeFalse();
        (await collab.CanViewAsync(Laura, macro.MacrocycleId)).Should().BeTrue();
        (await collab.DenyEditAsync(Laura, macro.MacrocycleId)).Should().NotBeNull();
        (await collab.DenyEditAsync(Oscar, macro.MacrocycleId)).Should().NotBeNull();
    }

    private static Macrocycle Macro(Ctx c, DateTime start, DateTime end)
    {
        var m = new Macrocycle { AthleteId = Ana, AthleteName = "Ana X", Name = "Temporada", CoachId = Oscar, TeamId = Club,
            StartDate = start, EndDate = end, CreatedAt = DateTime.UtcNow };
        c.Db.Macrocycles.Add(m);
        c.Db.SaveChanges();
        return m;
    }

    [Fact]
    public async Task MacroVigente_PasaAlUnicoEquipoActual_YLoEditaSinPermiso()
    {
        var c = Create();
        var now = DateTime.Now.Date;
        var active = Macro(c, now.AddDays(-30), now.AddDays(60));
        var old = Macro(c, now.AddYears(-1), now.AddDays(-40));

        await c.Teams.RemoveAsync(Ana, Club, Ana);
        // Sin equipo todavía: no se mueve.
        c.Db.Macrocycles.Find(active.MacrocycleId)!.TeamId.Should().Be(Club);

        await new BocciaCoaching.Repositories.Teams.TeamRepository(c.Db).AddTeamMemberAsync(Nuevo, Ana);
        var moved = c.Db.Macrocycles.Find(active.MacrocycleId)!;
        moved.TeamId.Should().Be(Nuevo);
        moved.CoachId.Should().Be(Laura);
        c.Db.Macrocycles.Find(old.MacrocycleId)!.TeamId.Should().Be(Club); // el terminado queda como historial

        var collab = new MacrocycleCollabService(c.Db, Mock.Of<IMacrocycleService>(), Mock.Of<INotifier>(), new MacroChatSignal());
        (await collab.DenyEditAsync(Laura, active.MacrocycleId)).Should().BeNull();
        (await collab.CanViewAsync(Oscar, active.MacrocycleId)).Should().BeFalse();
    }

    [Fact]
    public async Task MacroVigente_ConDosEquiposActuales_NoSeMueve()
    {
        var c = Create();
        var now = DateTime.Now.Date;
        var active = Macro(c, now.AddDays(-10), now.AddDays(10));
        var otro = Guid.NewGuid();
        c.Db.Teams.Add(new Team { TeamId = otro, CoachId = Laura, NameTeam = "Liga", Status = true });
        c.Db.TeamsUsers.Add(new TeamUser { IdTeamUser = Guid.NewGuid(), TeamId = otro, UserId = Ana, Status = true });
        c.Db.TeamsUsers.Add(new TeamUser { IdTeamUser = Guid.NewGuid(), TeamId = Nuevo, UserId = Ana, Status = true });
        c.Db.SaveChanges();

        await c.Teams.RemoveAsync(Oscar, Club, Ana);
        c.Db.Macrocycles.Find(active.MacrocycleId)!.TeamId.Should().Be(Club);
    }

    [Fact]
    public async Task AlSalir_SiYaTieneOtroEquipo_ElMacroPasaDeUna()
    {
        var c = Create();
        var now = DateTime.Now.Date;
        var active = Macro(c, now.AddDays(-10), now.AddDays(10));
        c.Db.TeamsUsers.Add(new TeamUser { IdTeamUser = Guid.NewGuid(), TeamId = Nuevo, UserId = Ana, Status = true });
        c.Db.SaveChanges();

        await c.Teams.RemoveAsync(Ana, Club, Ana);
        c.Db.Macrocycles.Find(active.MacrocycleId)!.TeamId.Should().Be(Nuevo);
    }
}
