using BocciaCoaching.Data;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Repositories;
using BocciaCoaching.Repositories.Subscriptions;
using BocciaCoaching.Services.BackOffice;
using BocciaCoaching.Services.Features;
using BocciaCoaching.Services.Interfaces;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Services.Payments;
using BocciaCoaching.Utils;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>Planes separados por rol: cada quien ve, compra y usa solo los de su rol.</summary>
public class PlanAudienceTests
{
    private static ApplicationDbContext Db() => new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static SubscriptionType Plan(ApplicationDbContext db, string name, string? audience, int price, bool isDefault, params string[] features)
    {
        var p = new SubscriptionType
        {
            SubscriptionTypeId = Guid.NewGuid(), Name = name, Audience = audience, PriceInCents = price, IsActive = true,
            IsDefault = isDefault, Features = PlanFeatures.Serialize(features), CreatedAt = DateTime.UtcNow,
        };
        db.SubscriptionTypes.Add(p);
        return p;
    }

    private static Guid AddUser(ApplicationDbContext db, params Guid[] roles)
    {
        var id = Guid.NewGuid();
        db.Users.Add(new User { UserId = id, FirstName = "Ana", Email = $"{id}@x.com", CreatedAt = DateTime.UtcNow });
        foreach (var r in roles) db.UserRoles.Add(new UserRol { Id = Guid.NewGuid(), UserId = id, RolId = r });
        return id;
    }

    private static void Subscribe(ApplicationDbContext db, Guid user, SubscriptionType plan, DateTime? end = null) =>
        db.Subscriptions.Add(new Subscription
        {
            SubscriptionId = Guid.NewGuid(), UserId = user, SubscriptionTypeId = plan.SubscriptionTypeId,
            Status = "active", StartDate = DateTime.UtcNow, EndDate = end, Currency = "USD", CreatedAt = DateTime.UtcNow,
        });

    private static FeatureAccessService Access(ApplicationDbContext db) => new(new SubscriptionRepository(db), db);

    private static ManualPaymentService Payments(ApplicationDbContext db) => new(db, Mock.Of<INotifier>(),
        new BackOfficeNotifier(Mock.Of<IEmailService>(), Options.Create(new BackOfficeOptions()), NullLogger<BackOfficeNotifier>.Instance));

    [Fact]
    public async Task Al_bloquear_solo_se_ofrecen_los_planes_del_rol()
    {
        var db = Db();
        Plan(db, "Gratis E", "coach", 0, true);
        Plan(db, "Gratis A", "athlete", 0, true);
        Plan(db, "Entrenador Plus", "coach", 999, false, "coach.statistics");
        Plan(db, "Atleta Plus", "athlete", 499, false, "athlete.statistics");
        Plan(db, "Club", "organization", 4999, false, "coach.statistics", "athlete.statistics");
        var coach = AddUser(db, RoleIds.Coach);
        var athlete = AddUser(db, RoleIds.Athlete);
        await db.SaveChangesAsync();

        var c = (await Access(db).GetForUserAsync(coach, [AuthRoles.Coach], default)).Data!;
        c.Plan!.Name.Should().Be("Gratis E");
        c.Features.Single(f => f.Key == "coach.statistics").AvailableIn.Select(p => p.Name).Should().Equal("Entrenador Plus");

        var a = (await Access(db).GetForUserAsync(athlete, [AuthRoles.Athlete], default)).Data!;
        a.Plan!.Name.Should().Be("Gratis A");
        a.Features.Single(f => f.Key == "athlete.statistics").AvailableIn.Select(p => p.Name).Should().Equal("Atleta Plus");

        (await Payments(db).GetMineAsync(coach)).Data!.Plans.Select(p => p.Name).Should().Equal("Entrenador Plus");
        var mine = (await Payments(db).GetMineAsync(athlete)).Data!.Plans;
        mine.Select(p => p.Name).Should().Equal("Atleta Plus");
        mine[0].Features.Should().Contain("athlete.statistics").And.OnlyContain(k => k.StartsWith("athlete."));
    }

    [Fact]
    public async Task El_plan_de_un_rol_no_da_funciones_del_otro()
    {
        var db = Db();
        Plan(db, "Gratis E", "coach", 0, true);
        Plan(db, "Gratis A", "athlete", 0, true);
        var plus = Plan(db, "Entrenador Plus", "coach", 999, false, "coach.statistics");
        var both = AddUser(db, RoleIds.Coach, RoleIds.Athlete);
        Subscribe(db, both, plus);
        await db.SaveChangesAsync();

        (await Access(db).IsEnabledAsync(both, "coach.statistics", default)).Should().BeTrue();
        (await Access(db).IsEnabledAsync(both, "athlete.statistics", default)).Should().BeFalse();
    }

    [Fact]
    public async Task No_se_puede_comprar_un_plan_del_otro_rol()
    {
        var db = Db();
        var plus = Plan(db, "Entrenador Plus", "coach", 999, false, "coach.statistics");
        var athlete = AddUser(db, RoleIds.Athlete);
        await db.SaveChangesAsync();

        var r = await Payments(db).SubmitAsync(athlete, new SubmitManualPaymentDto { SubscriptionTypeId = plus.SubscriptionTypeId });
        r.Success.Should().BeFalse();
        r.Message.Should().Contain("solo para entrenadores");
    }

    [Fact]
    public async Task El_registro_asigna_el_plan_gratis_del_rol()
    {
        var db = Db();
        Plan(db, "Gratis E", "coach", 0, true);
        var free = Plan(db, "Gratis A", "athlete", 0, true);
        await db.SaveChangesAsync();
        var user = new User { UserId = Guid.NewGuid(), Email = "n@x.com", CreatedAt = DateTime.UtcNow };
        db.Users.Add(user);
        await DefaultPlanAssigner.AttachAsync(db, user, [RoleIds.Athlete]);
        await db.SaveChangesAsync();
        db.Subscriptions.Single(s => s.UserId == user.UserId).SubscriptionTypeId.Should().Be(free.SubscriptionTypeId);
    }

    [Fact]
    public async Task Separar_un_plan_deja_a_cada_uno_en_el_de_su_rol_sin_perder_funciones_ni_dias()
    {
        var db = Db();
        Plan(db, "Free", null, 0, true);
        var pro = Plan(db, "Pro", null, 1999, false, "coach.statistics", "athlete.statistics");
        var coach = AddUser(db, RoleIds.Coach);
        var athlete = AddUser(db, RoleIds.Athlete);
        var both = AddUser(db, RoleIds.Coach, RoleIds.Athlete);
        var end = DateTime.UtcNow.AddDays(20);
        foreach (var u in new[] { coach, athlete, both }) Subscribe(db, u, pro, end);
        db.Organizations.Add(new Organization { OrganizationId = Guid.NewGuid(), Name = "Club", Kind = "club", Status = "active", SubscriptionTypeId = pro.SubscriptionTypeId, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var r = await new PlanSplitter(db).SplitAsync(pro.SubscriptionTypeId);
        r.Success.Should().BeTrue(r.Message);
        r.Data!.AthletesMoved.Should().Be(1);
        r.Data.OrganizationsMoved.Should().Be(1);
        db.ChangeTracker.Clear();

        var plans = db.SubscriptionTypes.AsNoTracking().ToDictionary(p => p.SubscriptionTypeId);
        plans[r.Data.CoachPlanId].Name.Should().Be("Pro Entrenador");
        PlanFeatures.Parse(plans[r.Data.CoachPlanId].Features).EnabledKeys.Should().Equal("coach.statistics");
        PlanFeatures.Parse(plans[r.Data.AthletePlanId].Features).EnabledKeys.Should().Equal("athlete.statistics");
        PlanFeatures.Parse(plans[r.Data.OrganizationPlanId!.Value].Features).EnabledKeys.Should().HaveCount(2);

        Subscription Of(Guid u) => db.Subscriptions.AsNoTracking().Single(s => s.UserId == u);
        Of(coach).SubscriptionTypeId.Should().Be(r.Data.CoachPlanId);
        Of(both).SubscriptionTypeId.Should().Be(r.Data.CoachPlanId);
        Of(athlete).SubscriptionTypeId.Should().Be(r.Data.AthletePlanId);
        Of(athlete).EndDate.Should().Be(end);
        db.Organizations.Single().SubscriptionTypeId.Should().Be(r.Data.OrganizationPlanId);

        (await Access(db).IsEnabledAsync(athlete, "athlete.statistics", default)).Should().BeTrue();
        (await new PlanSplitter(db).SplitAsync(pro.SubscriptionTypeId)).Success.Should().BeFalse();
    }

    [Fact]
    public async Task Los_precios_en_pesos_salen_con_el_anual_calculado()
    {
        var db = Db();
        var plus = Plan(db, "Atleta Plus", "athlete", 499, false, "athlete.statistics");
        plus.PriceCopInCents = 1_490_000;
        var athlete = AddUser(db, RoleIds.Athlete);
        await db.SaveChangesAsync();
        var p = (await Payments(db).GetMineAsync(athlete)).Data!.Plans.Single();
        p.MonthlyPriceCopInCents.Should().Be(1_490_000);
        p.AnnualPriceCopInCents.Should().Be(1_490_000 * 12);
    }
}
