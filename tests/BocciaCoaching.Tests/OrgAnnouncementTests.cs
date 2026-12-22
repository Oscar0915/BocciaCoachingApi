using BocciaCoaching.Data;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Organizations;
using BocciaCoaching.Utils;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>Avisos de la entidad a sus miembros: notificación por persona según la audiencia.</summary>
public class OrgAnnouncementTests
{
    private static readonly Guid LigaAdmin = Guid.NewGuid();
    private static readonly Guid Coach = Guid.NewGuid();
    private static readonly Guid Nicol = Guid.NewGuid();
    private static readonly Guid Juan = Guid.NewGuid();
    private static readonly Guid Fuera = Guid.NewGuid();
    private static readonly Guid Liga = Guid.NewGuid();

    private sealed record Ctx(ApplicationDbContext Db, OrgAnnouncementService Service);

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
        User(LigaAdmin, "Oscar", RoleIds.Coach);
        User(Coach, "Carlos", RoleIds.Coach);
        User(Nicol, "Nicol", RoleIds.Athlete);
        User(Juan, "Juan", RoleIds.Athlete);
        User(Fuera, "Pedro", RoleIds.Coach);
        db.Organizations.Add(new Organization { OrganizationId = Liga, Name = "Liga Córdoba", Kind = "liga", CoachSeats = 2, AthleteSeats = 10 });
        void Member(Guid userId, string role, string status = "active") =>
            db.OrganizationMembers.Add(new OrganizationMember
            {
                OrganizationMemberId = Guid.NewGuid(), OrganizationId = Liga, UserId = userId,
                Role = role, Status = status, InvitedAt = DateTime.UtcNow, JoinedAt = DateTime.UtcNow,
            });
        Member(LigaAdmin, "admin");
        Member(Coach, "coach");
        Member(Nicol, "athlete");
        Member(Juan, "athlete", status: "removed");
        db.SaveChanges();
        return new Ctx(db, new OrgAnnouncementService(db));
    }

    [Fact]
    public async Task Aviso_a_atletas_notifica_solo_a_los_atletas_activos()
    {
        var c = Setup();

        (await c.Service.CountRecipientsAsync(LigaAdmin, Liga, "athletes")).Data.Should().Be(1); // Juan está retirado
        (await c.Service.CountRecipientsAsync(LigaAdmin, Liga, "all")).Data.Should().Be(2); // Carlos y Nicol; no quien envía

        var sent = await c.Service.SendAsync(LigaAdmin, Liga,
            new SendOrgAnnouncementDto { Title = "Entrenamiento cancelado", Message = "El del jueves se cancela por el clima.", Audience = "athletes" });
        sent.Success.Should().BeTrue();
        sent.Data!.Recipients.Should().Be(1);
        sent.Data.Audience.Should().Be("athletes");

        var inbox = await c.Db.NotificationMessage.ToListAsync();
        inbox.Should().HaveCount(1);
        inbox[0].ReceiverId.Should().Be(Nicol);
        inbox[0].Title.Should().Be("Liga Córdoba: Entrenamiento cancelado");

        var list = await c.Service.ListAsync(LigaAdmin, Liga);
        list.Data.Should().HaveCount(1);
        list.Data![0].SentByName.Should().Be("Oscar X");
    }

    [Fact]
    public async Task Solo_el_administrador_de_la_entidad_envia()
    {
        var c = Setup();
        var denied = await c.Service.SendAsync(Coach, Liga,
            new SendOrgAnnouncementDto { Title = "Concentración", Message = "Este sábado en el coliseo a las 8am.", Audience = "all" });
        denied.Success.Should().BeFalse();
        (await c.Db.NotificationMessage.CountAsync()).Should().Be(0);

        var badAudience = await c.Service.SendAsync(LigaAdmin, Liga,
            new SendOrgAnnouncementDto { Title = "Concentración", Message = "Este sábado en el coliseo a las 8am.", Audience = "entity-admins" });
        badAudience.Success.Should().BeFalse();
    }
}
