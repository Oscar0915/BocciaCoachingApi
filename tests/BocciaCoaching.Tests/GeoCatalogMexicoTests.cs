using BocciaCoaching.Services.Geo;
using FluentAssertions;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>ES: Municipios de México en el catálogo geográfico (clave INEGI con prefijo MX).</summary>
public class GeoCatalogMexicoTests
{
    private static IGeoCatalog Geo => GeoCatalog.Current;

    [Fact]
    public void Mexico_TieneLos2478MunicipiosYAlcaldias()
    {
        var mx = Geo.Country("MX");
        mx.Should().NotBeNull();
        mx!.HasMunicipalities.Should().BeTrue();
        Geo.SubdivisionsOf("MX").Sum(s => Geo.MunicipalitiesOf(s.Code).Count).Should().Be(2478);
        Geo.MunicipalitiesOf("MX-CMX").Should().HaveCount(16);
        Geo.MunicipalitiesOf("MX-OAX").Should().HaveCount(570);
    }

    [Theory]
    [InlineData("MX19039", "Monterrey", "MX-NLE")]
    [InlineData("MX14039", "Guadalajara", "MX-JAL")]
    [InlineData("MX23005", "Benito Juárez (Cancún)", "MX-ROO")]
    [InlineData("mx09015", "Cuauhtémoc", "MX-CMX")]
    public void Municipio_SeResuelvePorCodigo(string code, string name, string state)
    {
        var place = Geo.Place(code);
        place.Should().NotBeNull();
        place!.MunicipalityName.Should().Be(name);
        place.SubdivisionCode.Should().Be(state);
        place.CountryCode.Should().Be("MX");
    }

    [Fact]
    public void Municipio_SeEncuentraPorLaCiudad()
    {
        Geo.MatchMunicipality("MX", "MX-ROO", "Cancún")?.Code.Should().Be("MX23005");
        Geo.MatchMunicipality("MX", "MX-TAB", "Villahermosa")?.Code.Should().Be("MX27004");
        Geo.MatchMunicipality("MX", "MX-CHH", "Ciudad Juárez")?.Code.Should().Be("MX08037");
    }

    [Theory]
    [InlineData("CDMX", "MX-CMX")]
    [InlineData("Estado de México", "MX-MEX")]
    [InlineData("Coahuila", "MX-COA")]
    [InlineData("19", "MX-NLE")]
    public void Estado_SeReconoce(string text, string expected)
    {
        Geo.MatchSubdivision("MX", text)?.Code.Should().Be(expected);
    }
}
