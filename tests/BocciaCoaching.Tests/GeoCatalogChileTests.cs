using BocciaCoaching.Services.Geo;
using FluentAssertions;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>ES: Comunas de Chile en el catálogo geográfico (CUT de la SUBDERE con prefijo CL).</summary>
public class GeoCatalogChileTests
{
    private static IGeoCatalog Geo => GeoCatalog.Current;

    [Fact]
    public void Chile_TieneLas346ComunasEnSus16Regiones()
    {
        var chile = Geo.Country("CL");
        chile.Should().NotBeNull();
        chile!.HasMunicipalities.Should().BeTrue();
        chile.MunicipalityLabel.Should().Be("Comuna");

        var regions = Geo.SubdivisionsOf("CL");
        regions.Should().HaveCount(16);
        regions.Sum(r => Geo.MunicipalitiesOf(r.Code).Count).Should().Be(346);
        Geo.MunicipalitiesOf("CL-RM").Should().HaveCount(52);
    }

    [Theory]
    [InlineData("CL13101", "Santiago", "CL-RM")]
    [InlineData("CL05101", "Valparaíso", "CL-VS")]
    [InlineData("CL08101", "Concepción", "CL-BI")]
    [InlineData("CL12101", "Punta Arenas", "CL-MA")]
    [InlineData("cl16101", "Chillán", "CL-NB")]
    public void Comuna_SeResuelvePorCodigo(string code, string name, string region)
    {
        var place = Geo.Place(code);
        place.Should().NotBeNull();
        place!.MunicipalityName.Should().Be(name);
        place.SubdivisionCode.Should().Be(region);
        place.CountryCode.Should().Be("CL");
    }

    [Fact]
    public void CodigosChilenos_NoChocanConDivipola()
    {
        // 05101 es Ciudad Bolívar (Antioquia, Colombia); la comuna de Valparaíso es CL05101.
        Geo.Place("05101")!.CountryCode.Should().Be("CO");
        Geo.Place("CL05101")!.CountryCode.Should().Be("CL");
    }

    [Theory]
    [InlineData("Región Metropolitana", "CL-RM")]
    [InlineData("Región de Valparaíso", "CL-VS")]
    [InlineData("Aysén", "CL-AI")]
    [InlineData("O'Higgins", "CL-LI")]
    [InlineData("13", "CL-RM")]
    public void Region_SeReconocePorNombreCortoOCodigoCut(string text, string expected)
    {
        Geo.MatchSubdivision("CL", text)?.Code.Should().Be(expected);
    }

    [Fact]
    public void Comuna_SeReconocePorNombreDentroDeLaRegion()
    {
        Geo.MatchMunicipality("CL", "CL-RM", "Ñuñoa")?.Code.Should().Be("CL13120");
        var (place, error) = Geo.Normalize(null, null, null, "Viña del Mar", "Chile", "Valparaíso");
        error.Should().BeNull();
        place.MunicipalityCode.Should().Be("CL05109");
    }
}
