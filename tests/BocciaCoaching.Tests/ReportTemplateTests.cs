using BocciaCoaching.Data;
using BocciaCoaching.Services.Reports;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>Plantillas del informe PDF del atleta y su generación.</summary>
public class ReportTemplateTests
{
    private static readonly Guid Staff = Guid.NewGuid();

    private static ReportTemplateService Service(out ApplicationDbContext db)
    {
        db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options);
        return new ReportTemplateService(db);
    }

    [Fact]
    public async Task Solo_una_plantilla_puede_ser_la_estandar()
    {
        var service = Service(out var db);

        // Sin plantillas: la integrada es la estándar.
        var list = (await service.ListAsync()).Data!;
        list.First().IsBuiltIn.Should().BeTrue();
        list.First().IsDefault.Should().BeTrue();

        var a = await service.SaveAsync(Staff, null, new ReportTemplateDto
        {
            Name = "Informe federación",
            IsDefault = true,
            Components = new() { new() { Type = "cover" }, new() { Type = "evolution", Limit = 10 } },
        });
        a.Success.Should().BeTrue(a.Message);

        var b = await service.SaveAsync(Staff, null, new ReportTemplateDto
        {
            Name = "Informe corto",
            IsDefault = true,
            Components = new() { new() { Type = "cover" }, new() { Type = "kpis" } },
        });
        b.Success.Should().BeTrue(b.Message);

        db.ReportTemplates.Count(t => t.IsDefault).Should().Be(1);
        db.ReportTemplates.Single(t => t.IsDefault).Name.Should().Be("Informe corto");

        // La efectiva sin pedir plantilla es la estándar guardada; la integrada deja de serlo.
        (await service.EffectiveAsync(null)).Name.Should().Be("Informe corto");
        (await service.ListAsync()).Data!.First().IsDefault.Should().BeFalse();

        // Un componente inventado se rechaza.
        (await service.SaveAsync(Staff, null, new ReportTemplateDto
        {
            Name = "Rota",
            Components = new() { new() { Type = "grafico-magico" } },
        })).Success.Should().BeFalse();
    }

    [Fact]
    public async Task La_plantilla_pedida_gana_y_al_borrarla_vuelve_la_estandar()
    {
        var service = Service(out _);
        var saved = (await service.SaveAsync(Staff, null, new ReportTemplateDto
        {
            Name = "Solo bienestar",
            Components = new() { new() { Type = "cover" }, new() { Type = "wellness" } },
        })).Data!;

        (await service.EffectiveAsync(saved.ReportTemplateId)).Name.Should().Be("Solo bienestar");
        (await service.DeleteAsync(saved.ReportTemplateId!.Value)).Success.Should().BeTrue();
        (await service.EffectiveAsync(saved.ReportTemplateId)).IsBuiltIn.Should().BeTrue("borrada: vuelve la integrada");
    }

    [Fact]
    public void El_pdf_se_genera_con_todos_los_componentes()
    {
        QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
        var template = ReportCatalog.BuiltIn();
        template.Components = ReportCatalog.Items.Select(i => new ReportComponentDto
        {
            Type = i.Type,
            Text = i.Type == "notes" ? "Informe generado para la federación." : null,
        }).ToList();

        var pdf = AthleteReportPdf.Generate(template, AthleteReportDataService.Sample());
        pdf.Length.Should().BeGreaterThan(2000);
        System.Text.Encoding.ASCII.GetString(pdf, 0, 5).Should().Be("%PDF-");
    }
}
