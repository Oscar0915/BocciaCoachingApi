using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.Email;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.BackOffice;
using BocciaCoaching.Services.Biomedical;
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

/// <summary>Equipo biomédico: invitación, autorización del atleta, lesiones con días de baja y notas privadas.</summary>
public class BiomedTests
{
    private static readonly Guid Staff = Guid.NewGuid();
    private static readonly Guid LigaAdmin = Guid.NewGuid();
    private static readonly Guid Coach = Guid.NewGuid();
    private static readonly Guid Laura = Guid.NewGuid();
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid Nicol = Guid.NewGuid();
    private static readonly Guid Juan = Guid.NewGuid();
    private static readonly DateTime Hoy = new(2026, 12, 23);

    private sealed record Ctx(ApplicationDbContext Db, OrganizationService Orgs, BiomedService Bio, Guid OrgId);

    private static async Task<Ctx> SetupAsync()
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
        User(Laura, "Laura", "laura@x.com", RoleIds.Coach);
        User(Ana, "Ana", "ana@x.com", RoleIds.Athlete);
        User(Nicol, "Nicol", "nicol@x.com", RoleIds.Athlete);
        User(Juan, "Juan", "juan@x.com", RoleIds.Athlete);
        db.SaveChanges();

        var email = new Mock<IEmailService>();
        email.Setup(e => e.SendEmailNotificationAsync(It.IsAny<EmailNotificationDto>())).ReturnsAsync(true);
        var mail = new BackOfficeNotifier(email.Object, Options.Create(new BackOfficeOptions()), NullLogger<BackOfficeNotifier>.Instance);
        var bio = new BiomedService(db, Mock.Of<INotifier>());
        var orgs = new OrganizationService(db, Mock.Of<INotifier>(), mail, Mock.Of<IConfiguration>(), bio);
        var created = await orgs.AdminCreateAsync(Staff, new SaveOrganizationDto
        {
            Name = "Liga de Córdoba", Kind = "liga", CoachSeats = 2, AthleteSeats = 3, BiomedSeats = 1, AdminEmail = "oscar@liga.co",
        });
        created.Success.Should().BeTrue(created.Message);
        var c = new Ctx(db, orgs, bio, created.Data!.OrganizationId);
        await JoinAsync(c, "nicol@x.com", "athlete", Nicol);
        await JoinAsync(c, "juan@x.com", "athlete", Juan);
        return c;
    }

    private static async Task JoinAsync(Ctx c, string email, string role, Guid user, string? specialty = null)
    {
        var inv = await c.Orgs.InviteAsync(LigaAdmin, c.OrgId, new InviteOrgMemberDto { Email = email, Role = role, Specialty = specialty });
        inv.Success.Should().BeTrue(inv.Message);
        (await c.Orgs.AcceptAsync(user, inv.Data!.MemberId)).Success.Should().BeTrue();
    }

    private static SaveHealthProblemDto Hombro(string availability = "restricted") => new()
    {
        Kind = "injury", Region = "shoulder", Side = "right", Tissue = "tendon", Mechanism = "overuse",
        Diagnosis = "Tendinopatía del manguito rotador", Onset = "gradual", Context = "training",
        StartDate = Hoy.AddDays(-3), Availability = availability, Restriction = "Bajar lanzamientos 50 %",
    };

    [Fact]
    public async Task Al_aceptar_recibe_el_rol_y_ocupa_su_propio_cupo()
    {
        var c = await SetupAsync();
        (await c.Orgs.InviteAsync(LigaAdmin, c.OrgId, new InviteOrgMemberDto { Email = "laura@x.com", Role = "biomed" }))
            .Message.Should().Contain("especialidad");
        await JoinAsync(c, "laura@x.com", "biomed", Laura, "physio");
        c.Db.UserRoles.Should().Contain(r => r.UserId == Laura && r.RolId == RoleIds.Biomedical);

        var full = await c.Orgs.InviteAsync(LigaAdmin, c.OrgId, new InviteOrgMemberDto { Email = "otra@x.com", Role = "biomed", Specialty = "psych" });
        full.Message.Should().Contain("No quedan cupos");
        // Un entrenador de la entidad también puede ser parte del equipo biomédico.
        (await c.Orgs.InviteAsync(LigaAdmin, c.OrgId, new InviteOrgMemberDto { Email = "laura@x.com", Role = "coach" })).Success.Should().BeTrue();
    }

    [Fact]
    public async Task Sin_autorizacion_del_atleta_no_ve_ni_escribe_su_salud()
    {
        var c = await SetupAsync();
        await JoinAsync(c, "laura@x.com", "biomed", Laura, "physio");

        var athletes = (await c.Bio.AthletesAsync(Laura, c.OrgId, Hoy)).Data!;
        athletes.Should().HaveCount(2).And.OnlyContain(a => a.Consent == "pending");
        (await c.Bio.CreateProblemAsync(Laura, c.OrgId, Nicol, Hombro(), Hoy)).Success.Should().BeFalse();

        var mine = (await c.Bio.MyConsentsAsync(Nicol)).Data!;
        mine.Single().ProfessionalId.Should().Be(Laura);
        await c.Bio.DecideAsync(Nicol, new DecideBiomedConsentDto { OrganizationId = c.OrgId, ProfessionalId = Laura, Grant = true });

        (await c.Bio.CreateProblemAsync(Laura, c.OrgId, Nicol, Hombro(), Hoy)).Success.Should().BeTrue();
        (await c.Bio.CreateProblemAsync(Laura, c.OrgId, Juan, Hombro(), Hoy)).Success.Should().BeFalse();

        // Si lo revoca, deja de tener acceso.
        await c.Bio.DecideAsync(Nicol, new DecideBiomedConsentDto { OrganizationId = c.OrgId, ProfessionalId = Laura, Grant = false });
        (await c.Bio.MyConsentsAsync(Nicol)).Data!.Single().Status.Should().Be("revoked");
        (await c.Bio.AthleteAsync(Laura, c.OrgId, Nicol, Hoy)).Data!.Problems.Should().BeEmpty();
    }

    [Fact]
    public async Task Los_dias_de_baja_dan_la_gravedad_al_alta()
    {
        var c = await SetupAsync();
        await JoinAsync(c, "laura@x.com", "biomed", Laura, "physio");
        await c.Bio.DecideAsync(Nicol, new DecideBiomedConsentDto { OrganizationId = c.OrgId, ProfessionalId = Laura, Grant = true });

        var p = (await c.Bio.CreateProblemAsync(Laura, c.OrgId, Nicol, Hombro("unavailable"), Hoy)).Data!;
        p.TimeLossDays.Should().Be(4); // del 20 al 23 de diciembre
        p.Day.Should().Be(4);

        // El 25 ya entrena con restricción: no pudo entrenar del 20 al 24.
        var update = Hombro("restricted");
        (await c.Bio.UpdateProblemAsync(Laura, p.HealthProblemId, update, Hoy.AddDays(2))).Data!.TimeLossDays.Should().Be(5);
        var closed = (await c.Bio.CloseProblemAsync(Laura, p.HealthProblemId, new CloseHealthProblemDto(), Hoy.AddDays(10))).Data!;
        closed.Status.Should().Be("closed");
        closed.TimeLossDays.Should().Be(5);
        closed.Severity.Should().Be("mild");
    }

    [Fact]
    public async Task Las_notas_privadas_solo_las_ve_quien_las_escribio_y_el_alta_cierra_la_lesion()
    {
        var c = await SetupAsync();
        (await c.Orgs.AdminUpdateAsync(c.OrgId, new SaveOrganizationDto
        {
            Name = "Liga de Córdoba", Kind = "liga", CoachSeats = 2, AthleteSeats = 3, BiomedSeats = 2,
        })).Success.Should().BeTrue();
        await JoinAsync(c, "laura@x.com", "biomed", Laura, "physio");
        await JoinAsync(c, "carlos@x.com", "biomed", Coach, "psych");
        foreach (var pro in new[] { Laura, Coach })
            await c.Bio.DecideAsync(Nicol, new DecideBiomedConsentDto { OrganizationId = c.OrgId, ProfessionalId = pro, Grant = true });

        await c.Bio.CreateNoteAsync(Coach, c.OrgId, Nicol, new SaveClinicalNoteDto { Subjective = "Sesión", Visibility = "private" }, Hoy);
        var p = (await c.Bio.CreateProblemAsync(Laura, c.OrgId, Nicol, Hombro(), Hoy)).Data!;
        (await c.Bio.CreateNoteAsync(Laura, c.OrgId, Nicol, new SaveClinicalNoteDto
        {
            Type = "discharge", HealthProblemId = p.HealthProblemId, Plan = "Vuelve a entrenar", Visibility = "team",
        }, Hoy)).Success.Should().BeTrue();

        var seenByLaura = (await c.Bio.AthleteAsync(Laura, c.OrgId, Nicol, Hoy)).Data!;
        seenByLaura.Notes.Should().ContainSingle().Which.Type.Should().Be("discharge");
        seenByLaura.Problems.Single().Status.Should().Be("closed");
        (await c.Bio.AthleteAsync(Coach, c.OrgId, Nicol, Hoy)).Data!.Notes.Should().HaveCount(2);
    }

    [Fact]
    public async Task Quien_crea_la_cuenta_con_la_invitacion_entra_directo_al_equipo()
    {
        var c = await SetupAsync();
        (await c.Orgs.HasPendingBiomedInvitationAsync("nueva@x.com")).Should().BeFalse();
        (await c.Orgs.InviteAsync(LigaAdmin, c.OrgId, new InviteOrgMemberDto { Email = "nueva@x.com", Role = "biomed", Specialty = "doctor" }))
            .Success.Should().BeTrue();
        (await c.Orgs.HasPendingBiomedInvitationAsync(" Nueva@X.com ")).Should().BeTrue();

        // La cuenta se crea solo con el rol del equipo biomédico.
        var id = Guid.NewGuid();
        c.Db.Users.Add(new User { UserId = id, FirstName = "Diana", LastName = "R", Email = "nueva@x.com", CreatedAt = DateTime.UtcNow });
        c.Db.UserRoles.Add(new UserRol { Id = Guid.NewGuid(), UserId = id, RolId = RoleIds.Biomedical, DateCreation = DateTime.UtcNow });
        await c.Db.SaveChangesAsync();

        (await c.Orgs.ClaimBiomedInvitationsAsync("nueva@x.com")).Should().Be(1);
        (await c.Bio.MyMembershipsAsync(id)).Data!.Single().Specialty.Should().Be("doctor");
        (await c.Orgs.HasPendingBiomedInvitationAsync("nueva@x.com")).Should().BeFalse();
    }
}
