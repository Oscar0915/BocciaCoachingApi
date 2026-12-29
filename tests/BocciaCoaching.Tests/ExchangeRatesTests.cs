using BocciaCoaching.Data;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.BackOffice;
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

/// <summary>Los planes se cobran en dólares; la moneda del país es una referencia con la tasa del día.</summary>
public class ExchangeRatesTests
{
    private const string Json = """{"result":"success","time_last_update_unix":1798502401,"base_code":"USD","rates":{"USD":1,"COP":4123.45,"PEN":3.71}}""";

    private sealed class Fixed(ExchangeRateTable? table) : IExchangeRates
    {
        public Task<ExchangeRateTable?> GetAsync(CancellationToken ct = default) => Task.FromResult(table);
    }

    [Fact]
    public void Lee_las_tasas_y_rechaza_respuestas_con_error()
    {
        var table = ExchangeRates.Parse(Json)!;
        table.For("COP").Should().Be(4123.45m);
        table.For("XXX").Should().BeNull();
        table.UpdatedAt.Year.Should().Be(2026);
        ExchangeRates.Parse("""{"result":"error","error-type":"quota"}""").Should().BeNull();
    }

    [Theory]
    [InlineData("CO", "COP")]
    [InlineData("pe", "PEN")]
    [InlineData("ES", "EUR")]
    [InlineData("EC", "USD")]
    [InlineData("ZZ", null)]
    [InlineData(null, null)]
    public void Moneda_segun_el_pais(string? country, string? currency) => CountryCurrency.Of(country).Should().Be(currency);

    [Fact]
    public void Quien_ya_usa_dolares_o_no_tiene_pais_no_ve_referencia()
    {
        var table = ExchangeRates.Parse(Json);
        LocalCurrencyDto.For("EC", table).Should().BeNull();
        LocalCurrencyDto.For(null, table).Should().BeNull();
        LocalCurrencyDto.For("CO", null).Should().BeNull();
        LocalCurrencyDto.For("PE", table)!.Currency.Should().Be("PEN");
    }

    [Fact]
    public void El_valor_en_pesos_se_redondea_a_la_centena() =>
        ManualPaymentService.InPesos(999, 4123.45m).Should().Be(4_120_000); // 41.193,27 → 41.200

    [Fact]
    public async Task El_pago_en_pesos_guarda_la_tasa_y_el_administrador_ve_el_valor_esperado()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var user = Guid.NewGuid();
        var plan = Guid.NewGuid();
        db.Users.Add(new User { UserId = user, FirstName = "Ana", Email = "a@x.com", CountryCode = "PE", CreatedAt = DateTime.UtcNow });
        db.UserRoles.Add(new UserRol { Id = Guid.NewGuid(), UserId = user, RolId = RoleIds.Athlete });
        db.SubscriptionTypes.Add(new SubscriptionType { SubscriptionTypeId = plan, Name = "Atleta Plus", Audience = "athlete", PriceInCents = 999, IsActive = true, CreatedAt = DateTime.UtcNow });
        db.PaymentMethodSettings.Add(new PaymentMethodSetting { Key = "nequi", Name = "Nequi", Details = "300", Currency = "COP", Enabled = true });
        await db.SaveChangesAsync();
        var service = new ManualPaymentService(db, Mock.Of<INotifier>(),
            new BackOfficeNotifier(Mock.Of<IEmailService>(), Options.Create(new BackOfficeOptions()), NullLogger<BackOfficeNotifier>.Instance),
            exchangeRates: new Fixed(ExchangeRates.Parse(Json)));

        var mine = (await service.GetMineAsync(user)).Data!;
        mine.LocalCurrency!.Currency.Should().Be("PEN");
        mine.CopRate.Should().Be(4123.45m);

        var sent = await service.SubmitAsync(user, new SubmitManualPaymentDto
        {
            SubscriptionTypeId = plan, Period = "monthly", Method = "nequi", Amount = 41200, Currency = "COP",
            PaidAt = DateTime.UtcNow.AddHours(-1), Receipt = Convert.ToBase64String(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 1 }),
        });
        sent.Success.Should().BeTrue(sent.Message);
        var detail = (await service.AdminGetAsync(sent.Data!.Pending!.ManualPaymentId)).Data!;
        detail.PlanPriceInCents.Should().Be(999);
        detail.PlanCurrency.Should().Be("USD");
        detail.ExpectedAmountInCents.Should().Be(4_120_000);
        detail.ExchangeRate.Should().Be(4123.45m);
    }
}
