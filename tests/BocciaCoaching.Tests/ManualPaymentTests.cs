using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.Email;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.BackOffice;
using BocciaCoaching.Services.Interfaces;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Services.Payments;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>Pagos manuales: el usuario reporta el pago con su comprobante desde la app.</summary>
public class ManualPaymentTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid FreeId = Guid.NewGuid();
    private static readonly Guid ProId = Guid.NewGuid();

    // JPG mínimo (firma FF D8) en base64.
    private static readonly string Jpg = "data:image/jpeg;base64," + Convert.ToBase64String(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4 });

    private sealed record Ctx(ApplicationDbContext Db, ManualPaymentService Service, Mock<IEmailService> Email);

    private static Ctx Setup(bool nequiEnabled = true)
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Users.Add(new User { UserId = UserId, FirstName = "Laura", LastName = "M", Email = "laura@x.com", CreatedAt = DateTime.UtcNow });
        db.SubscriptionTypes.Add(new SubscriptionType { SubscriptionTypeId = FreeId, Name = "Free", IsDefault = true, IsActive = true, CreatedAt = DateTime.UtcNow });
        db.SubscriptionTypes.Add(new SubscriptionType { SubscriptionTypeId = ProId, Name = "Pro", PriceInCents = 999, IsActive = true, CreatedAt = DateTime.UtcNow });
        db.PaymentMethodSettings.Add(new PaymentMethodSetting { Key = "nequi", Name = "Nequi", Details = "300 000 0000", Currency = "COP", Enabled = nequiEnabled, SortOrder = 1 });
        db.PaymentMethodSettings.Add(new PaymentMethodSetting { Key = "paypal", Name = "PayPal", Currency = "USD", Enabled = false, SortOrder = 2 });
        db.SaveChanges();

        var email = new Mock<IEmailService>();
        email.Setup(e => e.SendEmailNotificationAsync(It.IsAny<EmailNotificationDto>())).ReturnsAsync(true);
        var mail = new BackOfficeNotifier(email.Object, Options.Create(new BackOfficeOptions { SupportTeamEmail = "equipo@x.com" }),
            NullLogger<BackOfficeNotifier>.Instance);
        return new Ctx(db, new ManualPaymentService(db, Mock.Of<INotifier>(), mail), email);
    }

    private static SubmitManualPaymentDto Valid() => new()
    {
        SubscriptionTypeId = ProId,
        Period = "monthly",
        Method = "nequi",
        Amount = 40000,
        Currency = "COP",
        PaidAt = DateTime.UtcNow.AddHours(-2),
        Reference = "M1234567",
        Receipt = Jpg,
    };

    [Fact]
    public async Task Lista_solo_planes_pagables_y_medios_activos_con_datos()
    {
        var c = Setup();
        var r = await c.Service.GetMineAsync(UserId);
        r.Data!.Plans.Select(p => p.Name).Should().Equal("Pro");
        r.Data.Plans[0].AnnualPriceInCents.Should().Be(999 * 12);
        r.Data.Methods.Select(m => m.Key).Should().Equal("nequi");
        r.Data.Pending.Should().BeNull();
    }

    [Fact]
    public async Task Reportar_deja_el_pago_en_revision_con_comprobante_y_avisa_al_equipo()
    {
        var c = Setup();
        var r = await c.Service.SubmitAsync(UserId, Valid());

        r.Success.Should().BeTrue(r.Message);
        r.Data!.Pending!.PlanName.Should().Be("Pro");
        r.Data.Pending.AmountInCents.Should().Be(4_000_000);
        r.Data.Pending.MethodName.Should().Be("Nequi");
        c.Db.ManualPaymentReceipts.Should().ContainSingle(x => x.ContentType == "image/jpeg");
        c.Email.Verify(e => e.SendEmailNotificationAsync(It.Is<EmailNotificationDto>(m => m.ToEmail == "equipo@x.com")), Times.Once);
    }

    [Fact]
    public async Task Solo_un_pago_en_revision_a_la_vez()
    {
        var c = Setup();
        (await c.Service.SubmitAsync(UserId, Valid())).Success.Should().BeTrue();
        var again = await c.Service.SubmitAsync(UserId, Valid());
        again.Success.Should().BeFalse();
        again.Message.Should().Contain("en revisión");
    }

    [Theory]
    [InlineData("paypal", "COP", 1, "medio de pago")]
    [InlineData("nequi", "EUR", 1, "COP o USD")]
    [InlineData("nequi", "COP", 0, "valor")]
    public async Task Valida_medio_moneda_y_valor(string method, string currency, int amount, string error)
    {
        var c = Setup();
        var dto = Valid();
        dto.Method = method;
        dto.Currency = currency;
        dto.Amount = amount;
        var r = await c.Service.SubmitAsync(UserId, dto);
        r.Success.Should().BeFalse();
        r.Message.Should().Contain(error);
    }

    [Fact]
    public async Task Rechaza_comprobante_que_no_es_imagen_ni_pdf()
    {
        var c = Setup();
        var dto = Valid();
        dto.Receipt = Convert.ToBase64String("hola mundo"u8.ToArray());
        var r = await c.Service.SubmitAsync(UserId, dto);
        r.Success.Should().BeFalse();
        r.Message.Should().Contain("Formato no admitido");
    }

    [Fact]
    public void Formatea_montos_en_pesos_y_dolares()
    {
        ManualPaymentService.Money(4_000_000, "COP").Should().Be("40.000 COP");
        ManualPaymentService.Money(999, "USD").Should().Be("9,99 USD");
    }
}
