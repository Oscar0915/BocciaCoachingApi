using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Services.Training;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>Copiar una sesión a otra fecha u otros atletas y moverla mientras no se haya iniciado.</summary>
public class SessionScheduleTests
{
    // Lunes 7 y lunes 14 de diciembre de 2026.
    private static readonly DateTime Week1 = new(2026, 12, 7);
    private static readonly DateTime Week2 = new(2026, 12, 14);
    private static readonly DateTime Today = new(2026, 12, 8);

    private static readonly Guid Coach = Guid.NewGuid();
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid Beto = Guid.NewGuid();
    private static readonly Guid Caro = Guid.NewGuid(); // sin plan en esas fechas
    private static readonly Guid TeamId = Guid.NewGuid();

    private sealed record Ctx(ApplicationDbContext Db, SessionScheduleService Svc, Mock<INotifier> Notifier,
        Guid AnaWeek1, Guid AnaWeek2, Guid BetoWeek2, Guid SessionId);

    private static Func<Guid, Task<bool>> Allow => _ => Task.FromResult(true);

    private static Ctx Create(string status = "programada", DateTime? started = null)
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        foreach (var (id, name) in new[] { (Coach, "Oscar"), (Ana, "Ana"), (Beto, "Beto"), (Caro, "Caro") })
            db.Users.Add(new User { UserId = id, FirstName = name, LastName = "Z", Email = $"{name}@x.com", CreatedAt = DateTime.UtcNow });
        db.Teams.Add(new Team { TeamId = TeamId, CoachId = Coach, NameTeam = "Córdoba", Status = true });

        Guid Micro(Guid athlete, DateTime start, Guid macroId)
        {
            var m = new Microcycle { MicrocycleId = Guid.NewGuid(), MacrocycleId = macroId, StartDate = start, EndDate = start.AddDays(6), Number = 1 };
            db.Microcycles.Add(m);
            return m.MicrocycleId;
        }
        var anaMacro = new Macrocycle { AthleteId = Ana, AthleteName = "Ana Z", CoachId = Coach, TeamId = TeamId, Name = "Nacional", StartDate = Week1, EndDate = Week2.AddDays(6) };
        var betoMacro = new Macrocycle { AthleteId = Beto, AthleteName = "Beto Z", CoachId = Coach, TeamId = TeamId, Name = "Nacional", StartDate = Week1, EndDate = Week2.AddDays(6) };
        db.Macrocycles.AddRange(anaMacro, betoMacro);
        var a1 = Micro(Ana, Week1, anaMacro.MacrocycleId);
        var a2 = Micro(Ana, Week2, anaMacro.MacrocycleId);
        Micro(Beto, Week1, betoMacro.MacrocycleId);
        var b2 = Micro(Beto, Week2, betoMacro.MacrocycleId);

        var group = Guid.NewGuid();
        var session = new TrainingSession
        {
            TrainingSessionId = Guid.NewGuid(),
            MicrocycleId = a1,
            DayOfWeek = "miercoles",
            Duration = 90,
            Status = status,
            StartTime = started,
            ScheduledTime = "08:00",
            PlannedRpe = 6,
            ThrowPercentage = 20,
            AthleteRpe = 7,
            PhotoEvidence1 = "foto.jpg",
            Parts =
            {
                new SessionPart
                {
                    SessionPartId = Guid.NewGuid(), Name = "Técnica", Order = 1, AthleteRpe = 5,
                    Sections =
                    {
                        new SessionSection { SessionSectionId = Guid.NewGuid(), Name = "Serie 1", NumberOfThrows = 12, SetGroupId = group, SetIndex = 1, Hits = 8, Status = started == null ? "pendiente" : "terminada", CreatedAt = Week1 },
                        new SessionSection { SessionSectionId = Guid.NewGuid(), Name = "Serie 2", NumberOfThrows = 12, SetGroupId = group, SetIndex = 2, CoachHits = 9, CreatedAt = Week1 },
                    },
                },
            },
        };
        db.TrainingSessions.Add(session);
        db.SaveChanges();
        var notifier = new Mock<INotifier>();
        return new Ctx(db, new SessionScheduleService(db, notifier.Object), notifier, a1, a2, b2, session.TrainingSessionId);
    }

    [Fact]
    public void NombresYFechasDeLosDias()
    {
        SessionScheduleService.DayName(new DateTime(2026, 12, 13)).Should().Be("domingo");
        SessionScheduleService.DayName(new DateTime(2026, 12, 16)).Should().Be("miercoles");
        SessionScheduleService.SessionDate(Week1, "miércoles").Should().Be(new DateTime(2026, 12, 9));
    }

    [Fact]
    public async Task Copiar_AOtraFechaYOtroAtleta_SinNadaDeLaEjecucion()
    {
        var c = Create();
        var r = await c.Svc.CopyAsync(c.SessionId, new CopySessionDto { Date = new DateTime(2026, 12, 17), AthleteIds = new() { Ana, Beto, Caro } },
            Coach, Today, Allow);

        r.Status.Should().Be(ResultStatus.Ok);
        r.Data.Created.Select(x => x.MicrocycleId).Should().BeEquivalentTo(new[] { c.AnaWeek2, c.BetoWeek2 });
        r.Data.Created.Should().OnlyContain(x => x.DayOfWeek == "jueves");
        r.Data.Skipped.Should().ContainSingle().Which.Should().StartWith("Caro Z");

        var copy = c.Db.TrainingSessions.Include(s => s.Parts).ThenInclude(p => p.Sections).AsNoTracking()
            .Single(s => s.MicrocycleId == c.BetoWeek2);
        copy.Status.Should().Be("programada");
        copy.ScheduledTime.Should().Be("08:00");
        copy.PlannedRpe.Should().Be(6);
        copy.AthleteRpe.Should().BeNull();
        copy.PhotoEvidence1.Should().BeNull();
        var sections = copy.Parts.Single().Sections.OrderBy(s => s.SetIndex).ToList();
        sections.Select(s => s.Name).Should().Equal("Serie 1", "Serie 2");
        sections.Should().OnlyContain(s => s.Hits == null && s.CoachHits == null && s.Status == "pendiente");
        sections.Select(s => s.SetGroupId).Distinct().Should().ContainSingle().Which.Should().NotBeNull();
        copy.Parts.Single().AthleteRpe.Should().BeNull();

        // La original queda igual.
        c.Db.TrainingSessions.AsNoTracking().Single(s => s.TrainingSessionId == c.SessionId).AthleteRpe.Should().Be(7);
    }

    [Fact]
    public async Task Copiar_AlPasado_NoSePermite()
    {
        var c = Create();
        var r = await c.Svc.CopyAsync(c.SessionId, new CopySessionDto { Date = new DateTime(2026, 12, 7) }, Coach, Today, Allow);
        r.Status.Should().Be(ResultStatus.Invalid);
    }

    [Fact]
    public async Task Mover_AOtraSemanaYHora_YAvisaAlAtleta()
    {
        var c = Create();
        var r = await c.Svc.MoveAsync(c.SessionId, new MoveSessionDto { Date = new DateTime(2026, 12, 15), ScheduledTime = "16:30" }, Coach, Today, Allow);

        r.Status.Should().Be(ResultStatus.Ok);
        var s = c.Db.TrainingSessions.AsNoTracking().Single(x => x.TrainingSessionId == c.SessionId);
        s.MicrocycleId.Should().Be(c.AnaWeek2);
        s.DayOfWeek.Should().Be("martes");
        s.ScheduledTime.Should().Be("16:30");
        c.Notifier.Verify(n => n.NotifyAsync(Ana, Coach, It.IsAny<string>(), "Sesión reprogramada", It.IsAny<string>(),
            c.SessionId, It.IsAny<CancellationToken>(), It.IsAny<string?>()), Times.Once);
    }

    [Theory]
    [InlineData("en_proceso", false)]
    [InlineData("programada", true)]
    [InlineData("terminada", false)]
    public async Task Mover_UnaSesionIniciada_NoSePermite(string status, bool startedAt)
    {
        var c = Create(status, startedAt ? new DateTime(2026, 12, 8, 9, 0, 0) : null);
        var r = await c.Svc.MoveAsync(c.SessionId, new MoveSessionDto { Date = new DateTime(2026, 12, 10) }, Coach, Today, Allow);
        r.Status.Should().Be(ResultStatus.Invalid);
        r.Message.Should().Contain("aún no se ha iniciado");
    }

    [Fact]
    public async Task Mover_SinSemanaPlanificada_OSinPermiso()
    {
        var c = Create();
        (await c.Svc.MoveAsync(c.SessionId, new MoveSessionDto { Date = new DateTime(2027, 1, 20) }, Coach, Today, Allow))
            .Status.Should().Be(ResultStatus.Invalid);
        (await c.Svc.MoveAsync(c.SessionId, new MoveSessionDto { Date = new DateTime(2026, 12, 15) }, Coach, Today, _ => Task.FromResult(false)))
            .Status.Should().Be(ResultStatus.Forbidden);
    }

    [Fact]
    public async Task Opciones_IncluyenAtletasDelEquipoConPlan()
    {
        var c = Create();
        var o = (await c.Svc.OptionsAsync(c.SessionId, Today, Allow)).Data;
        o.Date.Should().Be(new DateTime(2026, 12, 9));
        o.CanMove.Should().BeTrue();
        o.AthleteName.Should().Be("Ana Z");
        o.Athletes.Select(a => a.Name).Should().Equal("Ana Z", "Beto Z");
        o.Athletes[0].From.Should().Be(Today);
        o.Athletes[0].To.Should().Be(Week2.AddDays(6));
    }
}
