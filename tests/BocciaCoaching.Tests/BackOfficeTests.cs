using BocciaCoaching.Data;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.BackOffice;
using BocciaCoaching.Models.DTO.Email;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.BackOffice;
using BocciaCoaching.Services.Interfaces;
using BocciaCoaching.Utils;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace BocciaCoaching.Tests;

public class ColombianCalendarTests
{
    [Fact]
    public void Festivos2026_CoincidenConElCalendarioOficial()
    {
        var expected = new[]
        {
            "01-01", "01-12", "03-23", "04-02", "04-03", "05-01", "05-18", "06-08", "06-15",
            "06-29", "07-20", "08-07", "08-17", "10-12", "11-02", "11-16", "12-08", "12-25"
        };

        ColombianCalendar.HolidaysOf(2026).OrderBy(d => d).Select(d => d.ToString("MM-dd"))
            .Should().Equal(expected);
        ColombianCalendar.EasterSunday(2026).Should().Be(new DateTime(2026, 4, 5));
    }

    [Theory]
    [InlineData("2026-11-30", 15, "2026-12-22")] // salta el 8 de diciembre
    [InlineData("2026-12-04", 1, "2026-12-07")]  // viernes + 1 = lunes
    [InlineData("2026-03-27", 5, "2026-04-07")]  // salta Jueves y Viernes Santo
    public void AddBusinessDays_NoCuentaElDiaDeInicioNiFestivos(string start, int days, string expected)
        => ColombianCalendar.AddBusinessDays(DateTime.Parse(start), days).Should().Be(DateTime.Parse(expected));

    [Fact]
    public void BusinessDaysBetween_EsSimetricoConSigno()
    {
        ColombianCalendar.BusinessDaysBetween(new DateTime(2026, 11, 30), new DateTime(2026, 12, 22)).Should().Be(15);
        ColombianCalendar.BusinessDaysBetween(new DateTime(2026, 12, 22), new DateTime(2026, 11, 30)).Should().Be(-15);
    }
}

public class PasswordPolicyTests
{
    [Theory]
    [InlineData("abcd1234", true)]
    [InlineData("abcdefgh", false)]
    [InlineData("12345678", false)]
    [InlineData("a1b2c3", false)]
    [InlineData("", false)]
    public void Validate(string password, bool valid)
        => (PasswordPolicy.Validate(password) is null).Should().Be(valid);

    [Fact]
    public void GenerateTemporary_CumpleLaPoliticaYEsAleatoria()
    {
        var passwords = Enumerable.Range(0, 50).Select(_ => PasswordPolicy.GenerateTemporary()).ToList();
        passwords.Should().OnlyContain(p => PasswordPolicy.Validate(p) == null && p.Length == 12);
        passwords.Distinct().Should().HaveCount(50);
    }
}

public class PqrsAndTicketServiceTests
{
    private static readonly Guid RequesterId = Guid.NewGuid();
    private static readonly Guid SupportId = Guid.NewGuid();

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static (ApplicationDbContext Db, BackOfficeNotifier Notifier, BackOfficeClock Clock, Mock<IEmailService> Email, IOptions<BackOfficeOptions> Options) Setup()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options);

        db.Users.Add(new User { UserId = RequesterId, FirstName = "Ana", Email = "ana@x.com", CreatedAt = DateTime.UtcNow });
        db.Users.Add(new User { UserId = SupportId, FirstName = "Sofi", Email = "sofi@x.com", CreatedAt = DateTime.UtcNow });
        db.UserRoles.Add(new UserRol { Id = Guid.NewGuid(), UserId = SupportId, RolId = RoleIds.Support });
        db.SaveChanges();

        var options = Options.Create(new BackOfficeOptions { SupportTeamEmail = "equipo@x.com" });
        var email = new Mock<IEmailService>();
        email.Setup(e => e.SendEmailNotificationAsync(It.IsAny<EmailNotificationDto>())).ReturnsAsync(true);
        var notifier = new BackOfficeNotifier(email.Object, options, NullLogger<BackOfficeNotifier>.Instance);
        // Lunes 30 de noviembre de 2026, 10:00 en Bogotá
        var clock = new BackOfficeClock(new FixedTime(new DateTimeOffset(2026, 11, 30, 15, 0, 0, TimeSpan.Zero)), options);
        return (db, notifier, clock, email, options);
    }

    private static ICaseSequenceRepository Sequence(string number)
    {
        var mock = new Mock<ICaseSequenceRepository>();
        mock.Setup(s => s.NextNumberAsync(It.IsAny<string>(), 2026, It.IsAny<CancellationToken>())).ReturnsAsync(number);
        return mock.Object;
    }

    [Fact]
    public async Task Pqrs_FlujoCompleto_RadicaRespondeYOcultaNotasInternas()
    {
        var (db, notifier, clock, email, options) = Setup();
        var service = new PqrsService(db, Sequence("PQRS-2026-000001"), notifier, clock, options, NullLogger<PqrsService>.Instance);

        var created = await service.CreateAsync(RequesterId, new CreatePqrsDto
        {
            Type = PqrsType.Queja, Subject = "Cobro duplicado", Description = "Me cobraron dos veces"
        });

        created.Status.Should().Be(ResultStatus.Created);
        created.Data!.FilingNumber.Should().Be("PQRS-2026-000001");
        created.Data.DueDate.Should().Be(new DateOnly(2026, 12, 22));
        created.Data.BusinessDaysRemaining.Should().Be(15);
        email.Verify(e => e.SendEmailNotificationAsync(It.Is<EmailNotificationDto>(m => m.ToEmail == "ana@x.com")), Times.Once);
        email.Verify(e => e.SendEmailNotificationAsync(It.Is<EmailNotificationDto>(m => m.ToEmail == "equipo@x.com")), Times.Once);

        var id = created.Data.PqrsId;
        (await service.AssignAsync(SupportId, id, new AssignCaseDto { AssignedToId = RequesterId })).Status.Should().Be(ResultStatus.Invalid);
        (await service.AssignAsync(SupportId, id, new AssignCaseDto { AssignedToId = SupportId })).Data!.Status.Should().Be(PqrsStatus.EnTramite);
        await service.CommentAsStaffAsync(SupportId, id, new PqrsStaffCommentDto { Message = "nota interna", IsInternal = true });

        var responded = await service.RespondAsync(SupportId, id, new PqrsRespondDto { Response = "Reintegramos el cobro." });
        responded.Data!.Status.Should().Be(PqrsStatus.Respondida);
        responded.Data.BusinessDaysRemaining.Should().BeNull();

        var mine = await service.GetMineByIdAsync(RequesterId, id);
        mine.Data!.Events.Should().NotContain(e => e.IsInternal);
        mine.Data.AssignedToName.Should().BeNull();

        (await service.GetMineByIdAsync(SupportId, id)).Status.Should().Be(ResultStatus.NotFound);
        (await service.ReopenAsync(RequesterId, id, new PqrsMessageDto { Message = "No veo el reintegro" })).Data!.Status.Should().Be(PqrsStatus.EnTramite);
        (await service.ChangeStatusAsync(SupportId, id, new PqrsChangeStatusDto { Status = PqrsStatus.Respondida })).Status.Should().Be(ResultStatus.Invalid);
    }

    [Fact]
    public async Task Ticket_SlaPrimeraRespuestaYRespuestaDelUsuario()
    {
        var (db, notifier, clock, _, options) = Setup();
        var service = new TicketService(db, Sequence("TCK-2026-000001"), notifier, clock, options, NullLogger<TicketService>.Instance);

        var created = await service.CreateAsync(RequesterId, new CreateTicketDto
        {
            Subject = "No carga", Description = "La pantalla queda en blanco", Category = TicketCategory.ErrorTecnico, Priority = TicketPriority.Urgente
        });

        created.Data!.Priority.Should().Be(TicketPriority.Alta, "el usuario no puede marcar Urgente");
        created.Data.DueAt.Should().Be(clock.UtcNow.AddHours(24));

        var id = created.Data.TicketId;
        var reply = await service.ReplyAsync(SupportId, id, new TicketStaffReplyDto { Message = "¿Qué versión usas?", Status = TicketStatus.EsperandoUsuario });
        reply.Data!.FirstResponseAt.Should().NotBeNull();
        reply.Data.AssignedToId.Should().Be(SupportId);
        reply.Data.Status.Should().Be(TicketStatus.EsperandoUsuario);

        (await service.AddRequesterMessageAsync(RequesterId, id, new TicketMessageDto { Message = "La 2.3.1" })).Data!.Status.Should().Be(TicketStatus.EnProgreso);

        var urgent = await service.ChangePriorityAsync(SupportId, id, new TicketChangePriorityDto { Priority = TicketPriority.Urgente });
        urgent.Data!.DueAt.Should().Be(created.Data.CreatedAt.AddHours(4));
        urgent.Data.IsOverdue.Should().BeFalse();

        await service.ReplyAsync(SupportId, id, new TicketStaffReplyDto { Message = "interna", IsInternal = true });
        (await service.GetMineByIdAsync(RequesterId, id)).Data!.Messages.Should().NotContain(m => m.IsInternal);
    }
}
