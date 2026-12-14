using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Services.Sharing;
using BocciaCoaching.Utils;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>Compartir información de un atleta entre entrenadores con su aprobación.</summary>
public class DataShareTests
{
    private static readonly Guid Athlete = Guid.NewGuid();
    private static readonly Guid Other = Guid.NewGuid();   // otro atleta en la misma evaluación
    private static readonly Guid Oscar = Guid.NewGuid();   // club
    private static readonly Guid Laura = Guid.NewGuid();   // selección
    private static readonly Guid Juan = Guid.NewGuid();    // entrenador sin relación

    private sealed record Ctx(ApplicationDbContext Db, DataShareService Svc, Guid Eval1, Guid Eval2);

    private static Ctx Create()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        foreach (var (id, name) in new[] { (Athlete, "Cristian"), (Other, "Ana"), (Oscar, "Oscar"), (Laura, "Laura"), (Juan, "Juan") })
            db.Users.Add(new User { UserId = id, FirstName = name, LastName = "X", Email = $"{name}@x.com", CreatedAt = DateTime.UtcNow });
        foreach (var c in new[] { Oscar, Laura, Juan })
            db.UserRoles.Add(new UserRol { Id = Guid.NewGuid(), UserId = c, RolId = RoleIds.Coach, DateCreation = DateTime.UtcNow });
        var club = Guid.NewGuid();
        var national = Guid.NewGuid();
        db.Teams.Add(new Team { TeamId = club, CoachId = Oscar, NameTeam = "Club Montería", Status = true });
        db.Teams.Add(new Team { TeamId = national, CoachId = Laura, NameTeam = "Selección Colombia", Status = true });
        db.TeamsUsers.Add(new TeamUser { IdTeamUser = Guid.NewGuid(), UserId = Athlete, TeamId = club, Status = true });
        db.TeamsUsers.Add(new TeamUser { IdTeamUser = Guid.NewGuid(), UserId = Athlete, TeamId = national, Status = true });
        db.TeamsUsers.Add(new TeamUser { IdTeamUser = Guid.NewGuid(), UserId = Other, TeamId = club, Status = true });

        Guid Strength(Guid team, Guid coach, DateTime date, params (Guid Athlete, decimal Score)[] throws)
        {
            var a = new AssessStrength { AssessStrengthId = Guid.NewGuid(), TeamId = team, CoachId = coach, EvaluationDate = date, CreatedAt = date };
            db.AssessStrengths.Add(a);
            var order = 1;
            foreach (var (who, score) in throws)
                db.EvaluationDetailStrengths.Add(new EvaluationDetailStrength
                {
                    EvaluationDetailStrengthId = Guid.NewGuid(), AssessStrengthId = a.AssessStrengthId, AthleteId = who,
                    ThrowOrder = order++, BoxNumber = 3, ScoreObtained = score, Status = true, CreatedAt = date,
                });
            return a.AssessStrengthId;
        }
        var e1 = Strength(club, Oscar, new DateTime(2026, 12, 1), (Athlete, 5), (Athlete, 3), (Other, 0));
        var e2 = Strength(national, Laura, new DateTime(2026, 12, 10), (Athlete, 4), (Athlete, 4));
        db.DailyWellnessAssessments.Add(new DailyWellness
        {
            AthleteId = Athlete, AssessmentDate = DateTime.UtcNow.Date, ScaleVersion = DailyWellness.McLeanScaleVersion,
            Sleep = 4, Fatigue = 4, MusclePain = 4, Stress = 4, Mood = 4, TotalScore = 20, AverageScore = 4, ReadinessLevel = "Green",
        });
        db.SaveChanges();
        return new Ctx(db, new DataShareService(db, Mock.Of<INotifier>()), e1, e2);
    }

    private static CreateDataShareDto Share(Guid recipient, params string[] scopes) => new()
    {
        AthleteId = Athlete, RecipientCoachId = recipient, Scopes = scopes.ToList(), Mode = "period", DurationDays = 90,
    };

    [Fact]
    public void Validacion()
    {
        DataShareRules.Validate(new CreateDataShareDto { Mode = "period" }).Should().Be("Elige qué información compartir.");
        DataShareRules.Validate(new CreateDataShareDto { Mode = "period", Scopes = new() { "wellness" }, DurationDays = 45 }).Should().NotBeNull();
        DataShareRules.Validate(new CreateDataShareDto { Mode = "items" }).Should().Be("Elige al menos una evaluación.");
        DataShareRules.Validate(new CreateDataShareDto { Mode = "period", Scopes = new() { "wellness", "raro" } }).Should().BeNull();
    }

    [Fact]
    public async Task ElEntrenadorComparte_ElAtletaAprueba_ElOtroVeSoloLoDelAtleta()
    {
        var c = Create();
        var created = await c.Svc.CreateAsync(Oscar, Share(Laura, "evaluations", "wellness"));
        created.Status.Should().Be(ResultStatus.Ok);
        created.Data.Status.Should().Be("pending");

        // Antes de aprobar no ve nada.
        (await c.Svc.SharedAthleteAsync(Laura, Athlete)).Status.Should().Be(ResultStatus.Forbidden);
        (await c.Svc.MineAsync(Athlete)).Data.Pending.Should().ContainSingle();
        (await c.Svc.DecideAsync(Oscar, created.Data.Id, true)).Status.Should().Be(ResultStatus.Forbidden);

        var approved = await c.Svc.DecideAsync(Athlete, created.Data.Id, true);
        approved.Data.ExpiresAt.Should().BeCloseTo(DateTime.UtcNow.AddDays(90), TimeSpan.FromMinutes(1));

        var seen = (await c.Svc.SharedAthleteAsync(Laura, Athlete)).Data;
        seen.Scopes.Should().Equal("evaluations", "wellness");
        seen.Training.Should().BeNull();
        var club = seen.Evaluations!.Single(e => e.Id == c.Eval1);
        club.Throws.Should().Be(2); // sin los lanzamientos de Ana
        club.Points.Should().Be(8);
        club.Percent.Should().Be(80);
        seen.Wellness.Should().ContainSingle();

        var detail = (await c.Svc.SharedEvaluationAsync(Laura, Athlete, "strength", c.Eval1)).Data;
        detail.Throws.Should().HaveCount(2);
        (await c.Svc.SharedWithMeAsync(Laura)).Data.Single().SharedBy.Should().Equal("Oscar X");
    }

    [Fact]
    public async Task SoloSusAtletas_YElQuePidePasaPorElAtleta()
    {
        var c = Create();
        var other = Share(Laura, "wellness");
        other.AthleteId = Other;
        (await c.Svc.CreateAsync(Laura, other)).Status.Should().Be(ResultStatus.Forbidden);

        var asked = await c.Svc.CreateAsync(Juan, new CreateDataShareDto
        {
            AthleteId = Athlete, Request = true, Scopes = new() { "training" }, Mode = "period",
        });
        asked.Data.Recipient.UserId.Should().Be(Juan);
        asked.Data.Status.Should().Be("pending");
        await c.Svc.DecideAsync(Athlete, asked.Data.Id, false);
        (await c.Svc.SharedAthleteAsync(Juan, Athlete)).Status.Should().Be(ResultStatus.Forbidden);
        (await c.Svc.DecideAsync(Athlete, asked.Data.Id, true)).Status.Should().Be(ResultStatus.Invalid);
    }

    [Fact]
    public async Task ElAtletaCompartePorItems_QuedaAprobadoYSoloEsaEvaluacion()
    {
        var c = Create();
        var r = await c.Svc.CreateAsync(Athlete, new CreateDataShareDto
        {
            AthleteId = Athlete, RecipientCoachId = Juan, Mode = "items",
            Items = new() { new ShareItemRef { Kind = "strength", Id = c.Eval2 } },
        });
        r.Data.Status.Should().Be("approved");
        r.Data.ExpiresAt.Should().BeNull();

        var seen = (await c.Svc.SharedAthleteAsync(Juan, Athlete)).Data;
        seen.Evaluations!.Select(e => e.Id).Should().Equal(c.Eval2);
        seen.OnlyItems.Should().BeTrue();
        (await c.Svc.SharedEvaluationAsync(Juan, Athlete, "strength", c.Eval1)).Status.Should().Be(ResultStatus.Forbidden);
    }

    [Fact]
    public async Task UnEntrenadorSoloEligeEvaluacionesDeSusEquipos()
    {
        var c = Create();
        (await c.Svc.ShareableEvaluationsAsync(Oscar, Athlete)).Data.Select(e => e.Id).Should().Equal(c.Eval1);
        (await c.Svc.ShareableEvaluationsAsync(Athlete, Athlete)).Data.Should().HaveCount(2);
        var bad = new CreateDataShareDto
        {
            AthleteId = Athlete, RecipientCoachId = Juan, Mode = "items",
            Items = new() { new ShareItemRef { Kind = "strength", Id = c.Eval2 } },
        };
        (await c.Svc.CreateAsync(Oscar, bad)).Status.Should().Be(ResultStatus.Invalid);
    }

    [Fact]
    public async Task QuitarYVencer_CortanElAcceso()
    {
        var c = Create();
        var a = await c.Svc.CreateAsync(Athlete, Share(Laura, "wellness"));
        (await c.Svc.SharedAthleteAsync(Laura, Athlete)).Status.Should().Be(ResultStatus.Ok);
        (await c.Svc.RevokeAsync(Juan, a.Data.Id)).Status.Should().Be(ResultStatus.Forbidden);
        (await c.Svc.RevokeAsync(Athlete, a.Data.Id)).Data.Status.Should().Be("revoked");
        (await c.Svc.SharedAthleteAsync(Laura, Athlete)).Status.Should().Be(ResultStatus.Forbidden);

        var b = await c.Svc.CreateAsync(Athlete, Share(Laura, "wellness"));
        var row = c.Db.DataShares.Single(x => x.DataShareId == b.Data.Id);
        row.ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
        c.Db.SaveChanges();
        (await c.Svc.SharedAthleteAsync(Laura, Athlete)).Status.Should().Be(ResultStatus.Forbidden);
        (await c.Svc.MineAsync(Athlete)).Data.History.Select(h => h.Status).Should().Contain("expired");
    }

    [Fact]
    public async Task EntrenadoresDelAtleta_ConSusEquipos()
    {
        var c = Create();
        var list = (await c.Svc.CoachesForAsync(Oscar, Athlete, null)).Data;
        list.Should().ContainSingle(p => p.UserId == Laura).Which.Detail.Should().Be("Selección Colombia");
        list.Should().NotContain(p => p.UserId == Oscar);
        (await c.Svc.CoachesForAsync(Oscar, Athlete, "jua")).Data.Select(p => p.UserId).Should().Equal(Juan);
    }
}
