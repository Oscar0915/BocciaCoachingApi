using BocciaCoaching.Services.Geo;
using FluentAssertions;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>ES: Municipios de Venezuela en el catálogo geográfico (código INE con prefijo VE).</summary>
public class GeoCatalogVenezuelaTests
{
    private static IGeoCatalog Geo => GeoCatalog.Current;

    [Fact]
    public void Venezuela_TieneLos335Municipios()
    {
        var ve = Geo.Country("VE");
        ve.Should().NotBeNull();
        ve!.HasMunicipalities.Should().BeTrue();
        Geo.SubdivisionsOf("VE").Sum(s => Geo.MunicipalitiesOf(s.Code).Count).Should().Be(335);
        Geo.MunicipalitiesOf("VE-M").Should().HaveCount(21);
        // Las Dependencias Federales no tienen municipios.
        Geo.MunicipalitiesOf("VE-W").Should().BeEmpty();
    }

    [Theory]
    [InlineData("VE0101", "Libertador (Caracas)", "VE-A")]
    [InlineData("VE1303", "Iribarren (Barquisimeto)", "VE-K")]
    [InlineData("VE2313", "Maracaibo", "VE-V")]
    [InlineData("ve1507", "Chacao", "VE-M")]
    public void Municipio_SeResuelvePorCodigo(string code, string name, string state)
    {
        var place = Geo.Place(code);
        place.Should().NotBeNull();
        place!.MunicipalityName.Should().Be(name);
        place.SubdivisionCode.Should().Be(state);
        place.CountryCode.Should().Be("VE");
    }

    [Fact]
    public void Municipio_SeEncuentraPorSuCiudadCapital()
    {
        Geo.MatchMunicipality("VE", "VE-K", "Barquisimeto")?.Code.Should().Be("VE1303");
        Geo.MatchMunicipality("VE", "VE-A", "Caracas")?.Code.Should().Be("VE0101");
        var (place, error) = Geo.Normalize(null, null, null, "Barquisimeto", "Venezuela", "Lara");
        error.Should().BeNull();
        place.MunicipalityCode.Should().Be("VE1303");
    }

    [Theory]
    [InlineData("Vargas", "VE-X")]
    [InlineData("Distrito Capital", "VE-A")]
    [InlineData("15", "VE-M")]
    public void Estado_SeReconoce(string text, string expected)
    {
        Geo.MatchSubdivision("VE", text)?.Code.Should().Be(expected);
    }
}
