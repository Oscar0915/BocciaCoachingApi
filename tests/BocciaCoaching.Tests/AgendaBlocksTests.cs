using BocciaCoaching.Data;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Agenda;
using BocciaCoaching.Services.Training;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>La agenda trae los bloques de cada sesión y los lanzamientos ya hechos (tablero de la semana).</summary>
public class AgendaBlocksTests
{
    [Fact]
    public async Task SesionConBloquesYLanzamientosHechos()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var coach = Guid.NewGuid();
        var athlete = Guid.NewGuid();
        var team = Guid.NewGuid();
        db.Users.Add(new User { UserId = coach, FirstName = "Oscar", LastName = "B", Email = "o@x.com", CreatedAt = DateTime.UtcNow });
        db.Users.Add(new User { UserId = athlete, FirstName = "Ana", LastName = "Z", Email = "a@x.com", CreatedAt = DateTime.UtcNow });
        db.Teams.Add(new Team { TeamId = team, CoachId = coach, NameTeam = "Córdoba", Status = true });
        var macro = new Macrocycle { AthleteId = athlete, AthleteName = "Ana Z", CoachId = coach, TeamId = team, Name = "Nacional",
            StartDate = new DateTime(2026, 12, 14), EndDate = new DateTime(2026, 12, 20) };
        db.Macrocycles.Add(macro);
        var micro = new Microcycle { MicrocycleId = Guid.NewGuid(), MacrocycleId = macro.MacrocycleId, Number = 9,
            StartDate = new DateTime(2026, 12, 14), EndDate = new DateTime(2026, 12, 20) };
        db.Microcycles.Add(micro);
        db.TrainingSessions.Add(new TrainingSession
        {
            TrainingSessionId = Guid.NewGuid(),
            MicrocycleId = micro.MicrocycleId,
            DayOfWeek = "martes",
            Status = "en_proceso",
            Parts =
            {
                new SessionPart
                {
                    SessionPartId = Guid.NewGuid(), Name = "Propulsión", Order = 1,
                    Sections =
                    {
                        new SessionSection { SessionSectionId = Guid.NewGuid(), Name = "A", NumberOfThrows = 12, Status = "terminada" },
                        new SessionSection { SessionSectionId = Guid.NewGuid(), Name = "B", NumberOfThrows = 12 },
                    },
                },
                new SessionPart
                {
                    SessionPartId = Guid.NewGuid(), Name = "Fuerza explosiva", Order = 2,
                    Sections = { new SessionSection { SessionSectionId = Guid.NewGuid(), Name = "C", NumberOfThrows = 6, EndTime = DateTime.Now } },
                },
            },
        });
        db.SaveChanges();
        var availability = new Mock<IAthleteAvailabilityService>();
        availability.Setup(a => a.ManyAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, AthleteAvailabilityDto>());

        var r = await new CoachAgendaService(db, availability.Object)
            .AgendaAsync(coach, new DateTime(2026, 12, 14), new DateTime(2026, 12, 20), null);

        var s = r.Data.Sessions.Single();
        s.Date.Should().Be(new DateTime(2026, 12, 15));
        s.Throws.Should().Be(30);
        s.DoneThrows.Should().Be(18);
        s.Blocks.Select(b => (b.Name, b.Throws)).Should().Equal(("Propulsión", 24), ("Fuerza explosiva", 6));
    }
}
