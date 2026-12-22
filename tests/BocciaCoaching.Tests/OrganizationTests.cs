using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.Email;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.BackOffice;
using BocciaCoaching.Services.Interfaces;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Services.Organizations;
using BocciaCoaching.Utils;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>Entidades: paquete con cupos, invitaciones, equipos y acceso al rendimiento.</summary>
public class OrganizationTests
{
    private static readonly Guid Staff = Guid.NewGuid();
    private static readonly Guid LigaAdmin = Guid.NewGuid();
    private static readonly Guid Coach = Guid.NewGuid();
    private static readonly Guid Nicol = Guid.NewGuid();
    private static readonly Guid Juan = Guid.NewGuid();
    private static readonly Guid ProId = Guid.NewGuid();

    private sealed record Ctx(ApplicationDbContext Db, OrganizationService Service);

    private static Ctx Setup()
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
        User(LigaAdmin, "Oscar", "oscar@liga.co", RoleIds.Coach);
        User(Coach, "Carlos", "carlos@x.com", RoleIds.Coach);
        User(Nicol, "Nicol", "nicol@x.com", RoleIds.Athlete);
        User(Juan, "Juan", "juan@x.com", RoleIds.Athlete);
        db.SubscriptionTypes.Add(new SubscriptionType { SubscriptionTypeId = ProId, Name = "Pro", PriceInCents = 999, IsActive = true, CreatedAt = DateTime.UtcNow });
        db.SaveChanges();

        var email = new Mock<IEmailService>();
        email.Setup(e => e.SendEmailNotificationAsync(It.IsAny<EmailNotificationDto>())).ReturnsAsync(true);
        var mail = new BackOfficeNotifier(email.Object, Options.Create(new BackOfficeOptions()), NullLogger<BackOfficeNotifier>.Instance);
        return new Ctx(db, new OrganizationService(db, Mock.Of<INotifier>(), mail, Mock.Of<IConfiguration>()));
    }

    private static async Task<Guid> CreateOrgAsync(Ctx c, int coaches = 1, int athletes = 1)
    {
        var r = await c.Service.AdminCreateAsync(Staff, new SaveOrganizationDto
        {
            Name = "Liga de Córdoba", Kind = "liga", Country = "Colombia", SubscriptionTypeId = ProId,
            CoachSeats = coaches, AthleteSeats = athletes, AdminEmail = "oscar@liga.co",
        });
        r.Success.Should().BeTrue(r.Message);
        return r.Data!.OrganizationId;
    }

    private static async Task JoinAsync(Ctx c, Guid orgId, string email, string role, Guid user, Guid? team = null)
    {
        var inv = await c.Service.InviteAsync(LigaAdmin, orgId, new InviteOrgMemberDto { Email = email, Role = role, TeamId = team });
        inv.Success.Should().BeTrue(inv.Message);
        (await c.Service.AcceptAsync(user, inv.Data!.MemberId)).Success.Should().BeTrue();
    }

    [Fact]
    public async Task El_back_office_crea_la_entidad_y_su_administrador_recibe_el_rol()
    {
        var c = Setup();
        var orgId = await CreateOrgAsync(c);
        c.Db.UserRoles.Should().Contain(r => r.UserId == LigaAdmin && r.RolId == RoleIds.Entity);
        (await c.Service.MineAsAdminAsync(LigaAdmin)).Data!.Single().OrganizationId.Should().Be(orgId);
    }

    [Fact]
    public async Task Las_invitaciones_ocupan_cupo_y_respetan_el_rol_de_la_cuenta()
    {
        var c = Setup();
        var orgId = await CreateOrgAsync(c, coaches: 1, athletes: 1);
        (await c.Service.InviteAsync(LigaAdmin, orgId, new InviteOrgMemberDto { Email = "nicol@x.com", Role = "coach" }))
            .Message.Should().Contain("no es de entrenador");
        (await c.Service.InviteAsync(LigaAdmin, orgId, new InviteOrgMemberDto { Email = "nicol@x.com", Role = "athlete" })).Success.Should().BeTrue();
        var full = await c.Service.InviteAsync(LigaAdmin, orgId, new InviteOrgMemberDto { Email = "juan@x.com", Role = "athlete" });
        full.Success.Should().BeFalse();
        full.Message.Should().Contain("No quedan cupos");
        // Un correo sin cuenta también se puede invitar (entrenador).
        (await c.Service.InviteAsync(LigaAdmin, orgId, new InviteOrgMemberDto { Email = "nuevo@x.com", Role = "coach" })).Success.Should().BeTrue();
    }

    [Fact]
    public async Task Al_aceptar_usa_el_plan_de_la_entidad_y_la_entidad_lo_ve()
    {
        var c = Setup();
        var orgId = await CreateOrgAsync(c);
        (await OrganizationPlan.ForMemberAsync(c.Db, Nicol)).Should().BeNull();
        await JoinAsync(c, orgId, "nicol@x.com", "athlete", Nicol);

        var grant = await OrganizationPlan.ForMemberAsync(c.Db, Nicol);
        grant!.Plan.Name.Should().Be("Pro");
        (await c.Service.AdministersAthleteAsync(LigaAdmin, Nicol)).Should().BeTrue();
        (await c.Service.AdministersAthleteAsync(Coach, Nicol)).Should().BeFalse();
    }

    [Fact]
    public async Task Arma_equipos_con_sus_miembros_y_al_salir_el_cupo_se_libera()
    {
        var c = Setup();
        var orgId = await CreateOrgAsync(c);
        await JoinAsync(c, orgId, "carlos@x.com", "coach", Coach);
        await JoinAsync(c, orgId, "nicol@x.com", "athlete", Nicol);

        var team = await c.Service.CreateTeamAsync(LigaAdmin, orgId, new SaveOrgTeamDto { Name = "Selección BC3", Categories = ["BC3"], CoachUserId = Coach });
        team.Success.Should().BeTrue(team.Message);
        var withAthlete = await c.Service.AddTeamAthletesAsync(LigaAdmin, orgId, team.Data!.TeamId, new OrgTeamAthletesDto { UserIds = [Nicol] });
        withAthlete.Data!.Athletes.Select(a => a.UserId).Should().Equal(Nicol);
        withAthlete.Data.CoachName.Should().StartWith("Carlos");
        // Juan no es miembro: no se puede agregar.
        (await c.Service.AddTeamAthletesAsync(LigaAdmin, orgId, team.Data.TeamId, new OrgTeamAthletesDto { UserIds = [Juan] })).Success.Should().BeFalse();

        (await c.Service.LeaveAsync(Nicol, orgId)).Success.Should().BeTrue();
        (await c.Service.AdministersAthleteAsync(LigaAdmin, Nicol)).Should().BeFalse();
        (await OrganizationPlan.ForMemberAsync(c.Db, Nicol)).Should().BeNull();
        c.Db.TeamsUsers.IgnoreQueryFilters().Single(tu => tu.UserId == Nicol).Status.Should().BeFalse();
        // Su cupo quedó libre.
        (await c.Service.InviteAsync(LigaAdmin, orgId, new InviteOrgMemberDto { Email = "juan@x.com", Role = "athlete" })).Success.Should().BeTrue();
    }

    [Fact]
    public async Task Un_paquete_vencido_no_da_plan_ni_permite_invitar()
    {
        var c = Setup();
        var orgId = await CreateOrgAsync(c);
        await JoinAsync(c, orgId, "nicol@x.com", "athlete", Nicol);
        var org = c.Db.Organizations.Single();
        org.EndsAt = DateTime.UtcNow.AddDays(-1);
        c.Db.SaveChanges();

        (await OrganizationPlan.ForMemberAsync(c.Db, Nicol)).Should().BeNull();
        (await c.Service.InviteAsync(LigaAdmin, orgId, new InviteOrgMemberDto { Email = "carlos@x.com", Role = "coach" }))
            .Message.Should().Contain("no está vigente");
    }

    [Fact]
    public async Task Solo_sus_administradores_gestionan_la_entidad()
    {
        var c = Setup();
        var orgId = await CreateOrgAsync(c);
        (await c.Service.MembersAsync(Coach, orgId)).Success.Should().BeFalse();
        (await c.Service.InviteAsync(Coach, orgId, new InviteOrgMemberDto { Email = "juan@x.com", Role = "athlete" })).Success.Should().BeFalse();
    }

    [Fact]
    public async Task La_entidad_edita_su_perfil_con_datos_legales_internacionales()
    {
        var c = Setup();
        var orgId = await CreateOrgAsync(c);
        var png = "data:image/png;base64," + Convert.ToBase64String(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0 });
        var r = await c.Service.SaveProfileAsync(LigaAdmin, orgId, new SaveOrganizationProfileDto
        {
            Name = "Liga de Boccia de Córdoba",
            Kind = "liga",
            ShortName = "LBC",
            Website = "ligabocciacordoba.org",
            ContactEmail = "Contacto@Liga.org",
            Phone = "+57 300 000 0000",
            LegalName = "Liga de Boccia del Departamento de Córdoba",
            TaxIdType = "NIT",
            TaxId = "900.123.456-7",
            RepName = "Oscar Ballesta",
            RepDocType = "Pasaporte",
            RepDocNumber = "AB123456",
            FoundedOn = new DateTime(2015, 3, 12),
            Logo = png,
            Affiliations = [new OrgAffiliationDto { Name = "Fecolboccia", Kind = "Federación nacional", Code = "LBC-23" }, new OrgAffiliationDto { Name = "  " }],
        });
        r.Success.Should().BeTrue(r.Message);
        r.Data!.LegalComplete.Should().BeTrue();
        r.Data.Website.Should().Be("https://ligabocciacordoba.org");
        r.Data.ContactEmail.Should().Be("contacto@liga.org");
        r.Data.Logo.Should().StartWith("data:image/png;base64,");
        r.Data.Affiliations.Should().ContainSingle(a => a.Code == "LBC-23");
        (await c.Service.MineAsAdminAsync(LigaAdmin)).Data!.Single().ShortName.Should().Be("LBC");

        // Un entrenador cualquiera no lo puede editar ni ver.
        (await c.Service.ProfileAsync(Coach, orgId)).Success.Should().BeFalse();
        // Teléfono sin formato internacional válido.
        (await c.Service.SaveProfileAsync(LigaAdmin, orgId, new SaveOrganizationProfileDto { Name = "Liga", Kind = "liga", Phone = "abc" }))
            .Success.Should().BeFalse();
    }

    [Fact]
    public async Task Quien_entra_por_la_entidad_queda_verificado_y_su_entrenador_no_suma_integrantes()
    {
        var c = Setup();
        var orgId = await CreateOrgAsync(c, coaches: 1, athletes: 2);
        await JoinAsync(c, orgId, "carlos@x.com", "coach", Coach);
        await JoinAsync(c, orgId, "nicol@x.com", "athlete", Nicol);

        var nicol = c.Db.Users.Single(u => u.UserId == Nicol);
        nicol.VerifiedAt.Should().NotBeNull();
        nicol.VerifiedRole.Should().Be("atleta");
        nicol.VerifiedSummary.Should().Contain("Liga de Córdoba");
        c.Db.Users.Single(u => u.UserId == Coach).VerifiedRole.Should().Be("entrenador");

        var team = await c.Service.CreateTeamAsync(LigaAdmin, orgId, new SaveOrgTeamDto { Name = "Selección BC3", Categories = ["BC3"], CoachUserId = Coach });
        (await BocciaCoaching.Infrastructure.Auth.OrgAccess.TeamOrganizationNameAsync(c.Db, team.Data!.TeamId))
            .Should().Be("Liga de Córdoba");

        // El entrenador no puede agregar a nadie al equipo de la entidad (ni aceptar invitaciones suyas).
        var teams = new TeamService(new BocciaCoaching.Repositories.Teams.TeamRepository(c.Db),
            Mock.Of<BocciaCoaching.Repositories.Statistic.Interfce.IStatisticAssessStrength>());
        var add = await teams.AddTeamMemberAsync(team.Data.TeamId, Juan);
        add.Success.Should().BeFalse();
        add.Message.Should().Contain("solo los agrega la entidad");
    }

    [Fact]
    public async Task Al_retirar_al_atleta_la_entidad_conserva_su_historial_hasta_la_salida()
    {
        var c = Setup();
        var orgId = await CreateOrgAsync(c);
        await JoinAsync(c, orgId, "nicol@x.com", "athlete", Nicol);
        (await BocciaCoaching.Infrastructure.Auth.OrgAccess.AthleteHistoryCutoffAsync(c.Db, LigaAdmin, Nicol))
            .Should().Be((true, (DateTime?)null));

        var member = c.Db.OrganizationMembers.Single(m => m.UserId == Nicol);
        (await c.Service.RemoveMemberAsync(LigaAdmin, orgId, member.OrganizationMemberId)).Success.Should().BeTrue();

        var (ok, until) = await BocciaCoaching.Infrastructure.Auth.OrgAccess.AthleteHistoryCutoffAsync(c.Db, LigaAdmin, Nicol);
        ok.Should().BeTrue();
        until.Should().NotBeNull();
        // Ya no es atleta activo: el resto de la información no se comparte.
        (await c.Service.AdministersAthleteAsync(LigaAdmin, Nicol)).Should().BeFalse();
        // Otra persona no ve nada.
        (await BocciaCoaching.Infrastructure.Auth.OrgAccess.AthleteHistoryCutoffAsync(c.Db, Coach, Nicol)).Ok.Should().BeFalse();

        var former = (await c.Service.FormerAthletesAsync(LigaAdmin, orgId)).Data!;
        former.Single().UserId.Should().Be(Nicol);
        former.Single().Status.Should().Be("removed");
        former.Single().EndedAt.Should().NotBeNull();
    }
}
