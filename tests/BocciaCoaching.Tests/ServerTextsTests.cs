using BocciaCoaching.Services.I18n;
using FluentAssertions;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>Textos del servidor en el idioma de cada receptor (es, en, pt).</summary>
public class ServerTextsTests
{
    [Fact]
    public void Normaliza_el_idioma()
    {
        ServerTexts.Normalize(null).Should().Be("es");
        ServerTexts.Normalize("ES").Should().Be("es");
        ServerTexts.Normalize("en-US").Should().Be("en");
        ServerTexts.Normalize("pt_BR").Should().Be("pt");
        ServerTexts.Normalize("fr").Should().Be("es");
    }

    [Fact]
    public void La_convocatoria_sale_en_el_idioma_del_atleta()
    {
        var date = new DateTime(2026, 12, 28);
        ServerTexts.ConvocationBody("es", "Oscar", "Nacional", date, "Bogotá")
            .Should().Be("Oscar te convocó a Nacional el 28 dic 2026 en Bogotá.");
        ServerTexts.ConvocationBody("en", "Oscar", "Nacional", date, "Bogotá")
            .Should().Be("Oscar called you up for Nacional on Dec 28, 2026 in Bogotá.");
        ServerTexts.ConvocationBody("pt", "Oscar", "Nacional", date, null)
            .Should().Be("Oscar convocou você para Nacional em 28 dez 2026.");
        ServerTexts.ConvocationTitle("pt", "Nacional").Should().Be("Convocação: Nacional");
    }

    [Fact]
    public void Los_resultados_y_recordatorios_se_traducen()
    {
        ServerTexts.ResultWhat("es", "oro", 1).Should().Be("medalla de oro");
        ServerTexts.ResultWhat("en", "plata", null).Should().Be("silver medal");
        ServerTexts.ResultWhat("pt", "bronce", null).Should().Be("medalha de bronze");
        ServerTexts.ResultWhat("en", "participacion", 4).Should().Be("place 4");
        ServerTexts.ResultWhat("pt", "participacion", null).Should().Be("participação");
        ServerTexts.WellnessReminderTitle("en").Should().Be("How did you wake up today?");
        ServerTexts.SessionReminderTitle("pt", new DateTime(2026, 1, 1, 18, 30, 0))
            .Should().Be("Hoje você treina às 18:30");
        ServerTexts.CompetitionCancelledTitle("es").Should().Be("Competencia cancelada");
    }
}
