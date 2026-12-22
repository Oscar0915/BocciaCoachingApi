using BocciaCoaching.Data;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Services.Reminders;
using BocciaCoaching.Services.Wellness;
using BocciaCoaching.Utils;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>Recordatorios automáticos: sesión una hora antes y bienestar diario, en la hora local del atleta.</summary>
public class ReminderTests
{
    private static readonly Guid Nicol = Guid.NewGuid();

    // Lunes 2026-12-21. A las 18:00 hora Bogotá son las 23:00 UTC.
    private static readonly DateTime MondayUtc = new(2026, 12, 21, 0, 0, 0, DateTimeKind.Utc);

    private static (ApplicationDbContext Db, Mock<INotifier> Notifier, ReminderScanService Scan) Setup(string? timeZone = "America/Bogota")
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options);
        db.Users.Add(new User { UserId = Nicol, FirstName = "Nicol", LastName = "X", Email = "nicol@x.com", TimeZone = timeZone, CreatedAt = DateTime.UtcNow });
        db.UserRoles.Add(new UserRol { Id = Guid.NewGuid(), UserId = Nicol, RolId = RoleIds.Athlete, DateCreation = DateTime.UtcNow });
        db.SaveChanges();
        var notifier = new Mock<INotifier>();
        var scan = new ReminderScanService(db, notifier.Object, Options.Create(new WellnessOptions()));
        return (db, notifier, scan);
    }

    private static Guid AddScheduledSession(ApplicationDbContext db, string dayOfWeek, string time)
    {
        var macro = new Macrocycle
        {
            MacrocycleId = Guid.NewGuid(), AthleteId = Nicol, CoachId = Guid.NewGuid(), TeamId = Guid.NewGuid(),
            Name = "Macro", StartDate = MondayUtc.Date.AddDays(-30), EndDate = MondayUtc.Date.AddDays(30), CreatedAt = DateTime.UtcNow,
        };
        var micro = new Microcycle
        {
            MicrocycleId = Guid.NewGuid(), MacrocycleId = macro.MacrocycleId, Macrocycle = macro,
            Number = 1, WeekNumber = 1, StartDate = MondayUtc.Date, EndDate = MondayUtc.Date.AddDays(6), Type = "carga",
        };
        var session = new TrainingSession
        {
            TrainingSessionId = Guid.NewGuid(), MicrocycleId = micro.MicrocycleId, Microcycle = micro,
            DayOfWeek = dayOfWeek, Status = "programada", ScheduledTime = time, Duration = 60,
        };
        db.AddRange(macro, micro, session);
        db.SaveChanges();
        return session.TrainingSessionId;
    }

    [Fact]
    public async Task Avisa_una_hora_antes_de_la_sesion_y_no_lo_repite()
    {
        var (db, notifier, scan) = Setup();
        var sessionId = AddScheduledSession(db, "Lunes", "18:00");

        // 16:30 en Bogotá: faltan 90 minutos, todavía no.
        (await scan.RunOnceAsync(MondayUtc.AddHours(21.5))).Should().Be(0);

        // 17:00 en Bogotá: faltan 60 minutos, se envía una sola vez.
        (await scan.RunOnceAsync(MondayUtc.AddHours(22))).Should().Be(1);
        (await scan.RunOnceAsync(MondayUtc.AddHours(22).AddMinutes(5))).Should().Be(0);
        notifier.Verify(n => n.NotifyAsync(Nicol, Nicol, NotificationKinds.Training,
            It.Is<string>(t => t.Contains("18:00")), It.IsAny<string>(), sessionId,
            It.IsAny<CancellationToken>(), It.Is<string?>(t => t == $"training-session:{sessionId}")), Times.Once);
        db.ReminderLogs.Count().Should().Be(1);
    }

    [Fact]
    public async Task No_avisa_si_el_atleta_apago_el_recordatorio_de_sesiones()
    {
        var (db, notifier, scan) = Setup();
        AddScheduledSession(db, "Lunes", "18:00");
        db.UserReminderSettings.Add(new UserReminderSetting { UserId = Nicol, SessionReminders = false });
        db.SaveChanges();

        (await scan.RunOnceAsync(MondayUtc.AddHours(22))).Should().Be(0);
        notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Recuerda_el_bienestar_a_la_hora_elegida_solo_si_no_lo_ha_respondido()
    {
        var (db, notifier, scan) = Setup();
        // Con equipo activo (el bienestar es parte del seguimiento del equipo).
        db.TeamsUsers.Add(new TeamUser { IdTeamUser = Guid.NewGuid(), TeamId = Guid.NewGuid(), UserId = Nicol, Status = true, DateCreation = DateTime.UtcNow });
        db.SaveChanges();

        // 6:50 en Bogotá (11:50 UTC): aún no es la hora (7:00 por defecto).
        (await scan.RunOnceAsync(MondayUtc.AddHours(11).AddMinutes(50))).Should().Be(0);

        // 7:05 en Bogotá: se envía, y no se repite ni a las 7:10.
        (await scan.RunOnceAsync(MondayUtc.AddHours(12).AddMinutes(5))).Should().Be(1);
        (await scan.RunOnceAsync(MondayUtc.AddHours(12).AddMinutes(10))).Should().Be(0);
        notifier.Verify(n => n.NotifyAsync(Nicol, Nicol, NotificationKinds.General,
            It.IsAny<string>(), It.IsAny<string>(), null, It.IsAny<CancellationToken>(), "wellness"), Times.Once);

        // Al día siguiente ya respondió: no se envía.
        db.DailyWellnessAssessments.Add(new DailyWellness
        {
            DailyWellnessId = Guid.NewGuid(), AthleteId = Nicol, AssessmentDate = MondayUtc.Date.AddDays(1),
            Sleep = 3, Stress = 3, Fatigue = 3, CreatedAt = DateTime.UtcNow,
        });
        db.SaveChanges();
        (await scan.RunOnceAsync(MondayUtc.AddDays(1).AddHours(12).AddMinutes(5))).Should().Be(0);
    }

    [Fact]
    public async Task Sin_equipo_no_hay_recordatorio_de_bienestar()
    {
        var (_, notifier, scan) = Setup();
        (await scan.RunOnceAsync(MondayUtc.AddHours(12).AddMinutes(5))).Should().Be(0);
        notifier.VerifyNoOtherCalls();
    }
}
