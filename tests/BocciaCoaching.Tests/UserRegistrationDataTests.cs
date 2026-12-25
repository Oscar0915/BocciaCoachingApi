using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.User;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Repositories;
using BocciaCoaching.Repositories.Subscriptions;
using BocciaCoaching.Services.Maintenance;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BocciaCoaching.Tests
{
    public class UserRegistrationDataTests
    {
        private static ApplicationDbContext NewContext() => new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

        [Fact]
        public async Task Mantenimiento_QuitaElDocumentoEnCeros_YRecuperaLaFechaSoloDelRegistro()
        {
            await using var context = NewContext();
            var terms = new DateTime(2026, 10, 3, 14, 0, 0, DateTimeKind.Utc);
            var plan = new DateTime(2026, 9, 1, 8, 0, 0, DateTimeKind.Utc);
            var known = new DateTime(2026, 8, 1, 0, 0, 0, DateTimeKind.Utc);
            User Add(string email, string? dni, DateTime? accepted = null, DateTime created = default)
            {
                var u = new User { UserId = Guid.NewGuid(), Email = email, Dni = dni, TermsAcceptedAt = accepted, CreatedAt = created };
                context.Users.Add(u);
                return u;
            }
            void Subscribe(User u, string notes) => context.Subscriptions.Add(new Subscription
                { SubscriptionId = Guid.NewGuid(), UserId = u.UserId, Status = "active", Currency = "USD", Notes = notes, StartDate = plan, CreatedAt = plan });

            var withTerms = Add("a@x.co", Guid.Empty.ToString(), terms);
            var withPlan = Add("b@x.co", "1003", null);
            var unknown = Add("c@x.co", Guid.Empty.ToString());
            var complete = Add("d@x.co", "55", terms, known);
            Subscribe(withPlan, DefaultPlanAssigner.Note);
            Subscribe(unknown, "Asignado por un administrador"); // no dice cuándo se registró
            await context.SaveChangesAsync();
            var service = new StatisticsMaintenanceService(context, NullLogger<StatisticsMaintenanceService>.Instance);

            await service.FixRegistrationDataAsync();
            await service.FixRegistrationDataAsync();

            withTerms.Dni.Should().BeNull();
            withTerms.CreatedAt.Should().Be(terms);
            withPlan.Dni.Should().Be("1003");
            withPlan.CreatedAt.Should().Be(plan);
            unknown.Dni.Should().BeNull();
            unknown.CreatedAt.Should().Be(default);
            complete.Dni.Should().Be("55");
            complete.CreatedAt.Should().Be(known);
        }
    }
}
