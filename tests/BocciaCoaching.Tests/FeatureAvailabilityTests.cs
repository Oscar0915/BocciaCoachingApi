using BocciaCoaching.Data;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Repositories.Interfaces;
using BocciaCoaching.Services.Features;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace BocciaCoaching.Tests;

public class FeatureAvailabilityTests
{
    [Fact]
    public async Task Una_funcion_apagada_no_se_ofrece_ni_aparece_para_nadie()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var premium = new SubscriptionType
        {
            SubscriptionTypeId = Guid.NewGuid(), Name = "Pro", IsActive = true,
            Features = PlanFeatures.Serialize(new[] { "coach.ranking", "coach.statistics" }),
        };
        var free = new SubscriptionType
        {
            SubscriptionTypeId = Guid.NewGuid(), Name = "Free", IsActive = true, IsDefault = true,
            Features = PlanFeatures.Serialize(new[] { "coach.statistics" }),
        };
        var repo = new Mock<ISubscriptionRepository>();
        repo.Setup(r => r.GetActiveByUserIdAsync(It.IsAny<Guid>())).ReturnsAsync((Subscription?)null);
        repo.Setup(r => r.GetAllSubscriptionTypesAsync()).ReturnsAsync(new[] { premium, free });
        repo.Setup(r => r.GetDefaultSubscriptionTypeAsync(It.IsAny<string?>())).ReturnsAsync(free);
        var service = new FeatureAccessService(repo.Object, db);
        var admin = Guid.NewGuid();
        var coach = Guid.NewGuid();
        var roles = new[] { AuthRoles.Coach };

        // Encendida: en el plan gratis está bloqueada con candado y se ofrece en Pro.
        var before = (await service.GetForUserAsync(coach, roles, default)).Data!.Features.Single(f => f.Key == "coach.ranking");
        before.Enabled.Should().BeFalse();
        before.Hidden.Should().BeFalse();
        before.AvailableIn.Should().ContainSingle(p => p.Name == "Pro");

        // Apagada: ya no aparece (oculta) ni se ofrece en ningún plan, y la API la rechaza.
        (await service.SetAvailabilityAsync(admin, "coach.ranking", false, default)).Success.Should().BeTrue();
        (await service.GetCatalogAsync(default)).Data!.Single(f => f.Key == "coach.ranking").Available.Should().BeFalse();
        var off = (await service.GetForUserAsync(coach, roles, default)).Data!.Features.Single(f => f.Key == "coach.ranking");
        off.Hidden.Should().BeTrue();
        off.Enabled.Should().BeFalse();
        off.AvailableIn.Should().BeEmpty();
        (await service.IsEnabledAsync(coach, "coach.ranking", default)).Should().BeFalse();
        (await service.IsEnabledAsync(coach, "coach.statistics", default)).Should().BeTrue();

        // Las fijas no se apagan; y al encenderla vuelve como estaba.
        (await service.SetAvailabilityAsync(admin, "coach.dashboard", false, default)).Success.Should().BeFalse();
        (await service.SetAvailabilityAsync(admin, "no.existe", false, default)).Success.Should().BeFalse();
        (await service.SetAvailabilityAsync(admin, "coach.ranking", true, default)).Success.Should().BeTrue();
        var back = (await service.GetForUserAsync(coach, roles, default)).Data!.Features.Single(f => f.Key == "coach.ranking");
        back.Hidden.Should().BeFalse();
        back.AvailableIn.Should().ContainSingle();
    }
}
