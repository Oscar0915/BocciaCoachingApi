using BocciaCoaching.Data;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.BackOffice;
using BocciaCoaching.Services.Interfaces;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Services.Organizations;
using BocciaCoaching.Services.SaremasDesign;
using BocciaCoaching.Services.Theory;
using BocciaCoaching.Utils;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>Back office ampliado: equipos, anuncios, pagos de entidades, contenido oficial y auditoría.</summary>
public class BackOfficeExtrasTests
{
    private static readonly Guid Staff = Guid.NewGuid();
    private static readonly Guid Carlos = Guid.NewGuid();
    private static readonly Guid Pedro = Guid.NewGuid();
    private static readonly Guid Nicol = Guid.NewGuid();

    private static ApplicationDbContext Db()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options);
        void User(Guid id, string name, string email, Guid role)
        {
            db.Users.Add(new User { UserId = id, FirstName = name, LastName = "X", Email = email, CreatedAt = DateTime.UtcNow });
            db.UserRoles.Add(new UserRol { Id = Guid.NewGuid(), UserId = id, RolId = role, DateCreation = DateTime.UtcNow });
        }
        User(Staff, "Sofi", "sofi@x.com", RoleIds.Admin);
        User(Carlos, "Carlos", "carlos@x.com", RoleIds.Coach);
        User(Pedro, "Pedro", "pedro@x.com", RoleIds.Coach);
        User(Nicol, "Nicol", "nicol@x.com", RoleIds.Athlete);
        db.SaveChanges();
        return db;
    }

    [Fact]
    public async Task El_back_office_busca_equipos_y_reasigna_al_responsable()
    {
        var db = Db();
        var teamId = Guid.NewGuid();
        db.Teams.Add(new Team { TeamId = teamId, NameTeam = "Halcones BC3", CoachId = Carlos, Status = true, Image = "data:image/png;base64,x", CreatedAt = DateTime.UtcNow });
        db.TeamsUsers.Add(new TeamUser { IdTeamUser = Guid.NewGuid(), TeamId = teamId, UserId = Nicol, Status = true, DateCreation = DateTime.UtcNow });
        db.SaveChanges();
        var service = new AdminTeamService(db, Mock.Of<INotifier>());

        var list = (await service.SearchAsync(new AdminTeamQuery { Search = "Halcones" })).Data!;
        list.TotalItems.Should().Be(1);
        list.Items[0].CoachName.Should().StartWith("Carlos");
        list.Items[0].MemberCount.Should().Be(1);

        // El atleta no puede quedar a cargo; otro entrenador sí.
        (await service.ReassignCoachAsync(Staff, teamId, new AdminTeamCoachDto { CoachUserId = Nicol })).Success.Should().BeFalse();
        (await service.ReassignCoachAsync(Staff, teamId, new AdminTeamCoachDto { CoachUserId = Pedro })).Success.Should().BeTrue();
        db.Teams.Single(t => t.TeamId == teamId).CoachId.Should().Be(Pedro);

        // Renombrar y quitar la imagen (contenido inapropiado).
        var updated = await service.UpdateAsync(Staff, teamId, new AdminSaveTeamDto { Name = "Equipo Córdoba", RemoveImage = true });
        updated.Data!.Name.Should().Be("Equipo Córdoba");
        updated.Data.HasImage.Should().BeFalse();

        (await service.SetStatusAsync(teamId, new AdminTeamStatusDto { Active = false })).Data!.Active.Should().BeFalse();
    }

    [Fact]
    public async Task Un_anuncio_para_entrenadores_crea_su_notificacion_y_queda_en_el_historial()
    {
        var db = Db();
        var email = new Mock<IEmailService>();
        var service = new AnnouncementService(db, email.Object);

        (await service.CountRecipientsAsync("coaches", null)).Data.Should().Be(2);

        var r = await service.SendAsync(Staff, new SendAnnouncementDto
        {
            Title = "Mantenimiento el sábado",
            Message = "La app estará fuera de servicio de 2 a 4 am.",
            Audience = "coaches",
        });
        r.Success.Should().BeTrue(r.Message);
        r.Data!.Recipients.Should().Be(2);
        db.NotificationMessage.Count(n => n.Title == "Mantenimiento el sábado").Should().Be(2);
        db.NotificationMessage.Should().OnlyContain(n => n.ReceiverId == Carlos || n.ReceiverId == Pedro);

        var list = (await service.ListAsync(new BocciaCoaching.Models.DTO.General.PageQuery())).Data!;
        list.Items.Single().SentByName.Should().StartWith("Sofi");

        // Audiencia inválida y entidad sin elegir.
        (await service.SendAsync(Staff, new SendAnnouncementDto { Title = "Hola mundo", Message = "Mensaje de prueba", Audience = "x" })).Success.Should().BeFalse();
        (await service.CountRecipientsAsync("org", null)).Success.Should().BeFalse();
    }

    [Fact]
    public async Task Un_pago_registrado_extiende_la_vigencia_del_paquete()
    {
        var db = Db();
        var email = new Mock<IEmailService>();
        email.Setup(e => e.SendEmailNotificationAsync(It.IsAny<BocciaCoaching.Models.DTO.Email.EmailNotificationDto>())).ReturnsAsync(true);
        var mail = new BackOfficeNotifier(email.Object, Options.Create(new BackOfficeOptions()), NullLogger<BackOfficeNotifier>.Instance);
        var service = new OrganizationService(db, Mock.Of<INotifier>(), mail, Mock.Of<IConfiguration>());
        var vencida = DateTime.UtcNow.AddDays(-10);
        var org = new Organization { OrganizationId = Guid.NewGuid(), Name = "Liga de Córdoba", Kind = "liga", Status = "active", EndsAt = vencida, CreatedAt = DateTime.UtcNow };
        db.Organizations.Add(org);
        db.SaveChanges();

        var r = await service.AdminAddPaymentAsync(Staff, org.OrganizationId, new SaveOrgPaymentDto
        {
            AmountInCents = 120000000,
            Currency = "cop",
            Method = "Transferencia",
            ExtendMonths = 12,
        });
        r.Success.Should().BeTrue(r.Message);
        // Estaba vencido: los 12 meses corren desde hoy.
        org.EndsAt.Should().BeCloseTo(DateTime.UtcNow.AddMonths(12), TimeSpan.FromMinutes(1));

        var payments = (await service.AdminPaymentsAsync(org.OrganizationId)).Data!;
        payments.Single().Currency.Should().Be("COP");
        payments.Single().PreviousEndsAt.Should().BeCloseTo(vencida, TimeSpan.FromSeconds(1));
        payments.Single().RecordedByName.Should().StartWith("Sofi");

        // Un pago sin extensión no toca la vigencia.
        var ends = org.EndsAt;
        (await service.AdminAddPaymentAsync(Staff, org.OrganizationId, new SaveOrgPaymentDto { AmountInCents = 1000 })).Success.Should().BeTrue();
        org.EndsAt.Should().Be(ends);
    }

    [Fact]
    public async Task El_contenido_oficial_creado_en_el_back_office_lo_ven_los_entrenadores()
    {
        var db = Db();
        var theory = new TheoryService(db, Mock.Of<INotifier>(), NullLogger<TheoryService>.Instance);
        var created = await theory.CreateQuestionAsync(Guid.Empty, new BocciaCoaching.Models.DTO.Theory.SaveQuestionDto
        {
            Type = "truefalse",
            Topic = "Reglamento",
            Text = "¿La bola blanca se llama diana?",
            Options = new() { new() { Id = "v", Correct = true } },
        });
        created.Success.Should().BeTrue(created.Message);

        // El entrenador la ve como oficial en su banco.
        var bank = (await theory.BankAsync(Carlos, null, null, "diana", "official")).Data!;
        bank.Questions.Should().Contain(q => q.Source == "official" && q.Text.Contains("diana"));

        var saremas = new SaremasTemplateService(db);
        var tpl = await saremas.SaveAsync(Guid.Empty, null, new BocciaCoaching.Models.DTO.AssessSaremas.SaremasTemplateDto
        {
            Name = "SAREMAS corto oficial",
            Plan = new() { Items = { new() { Number = 1, Component = "Salida", Diagonal = "Roja" } } },
        });
        tpl.Success.Should().BeTrue(tpl.Message);

        var forCoach = (await saremas.ListAsync(Carlos)).Data!;
        var official = forCoach.Single(t => t.Name == "SAREMAS corto oficial");
        official.IsBuiltIn.Should().BeTrue("el entrenador la usa pero no la edita");
        // Y puede usarla en una evaluación.
        var (plan, name, error) = await saremas.ResolveForEvaluationAsync(Carlos, official.TemplateId, null);
        error.Should().BeNull();
        name.Should().Be("SAREMAS corto oficial");
        plan!.Items.Should().HaveCount(1);
        // Pero no puede editarla ni borrarla.
        (await saremas.DeleteAsync(Carlos, official.TemplateId!.Value)).Success.Should().BeFalse();
    }
}
