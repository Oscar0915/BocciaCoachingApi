using BocciaCoaching.Services.Geo;
using FluentAssertions;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>ES: Distritos de Perú en el catálogo geográfico (ubigeo INEI con prefijo PE).</summary>
public class GeoCatalogPeruTests
{
    private static IGeoCatalog Geo => GeoCatalog.Current;

    [Fact]
    public void Peru_TieneLos1891Distritos()
    {
        var peru = Geo.Country("PE");
        peru.Should().NotBeNull();
        peru!.HasMunicipalities.Should().BeTrue();
        peru.MunicipalityLabel.Should().Be("Distrito");

        Geo.SubdivisionsOf("PE").Sum(s => Geo.MunicipalitiesOf(s.Code).Count).Should().Be(1891);
        // Provincia de Lima en Lima Metropolitana; el resto del departamento en Lima.
        Geo.MunicipalitiesOf("PE-LMA").Should().HaveCount(43);
        Geo.MunicipalitiesOf("PE-LIM").Should().HaveCount(128);
        Geo.MunicipalitiesOf("PE-CAL").Should().HaveCount(7);
    }

    [Theory]
    [InlineData("PE150122", "Miraflores", "PE-LMA")]
    [InlineData("PE040101", "Arequipa", "PE-ARE")]
    [InlineData("PE080101", "Cusco", "PE-CUS")]
    [InlineData("pe070101", "Callao", "PE-CAL")]
    [InlineData("PE150501", "San Vicente de Cañete", "PE-LIM")]
    public void Distrito_SeResuelvePorCodigo(string code, string name, string region)
    {
        var place = Geo.Place(code);
        place.Should().NotBeNull();
        place!.MunicipalityName.Should().Be(name);
        place.SubdivisionCode.Should().Be(region);
        place.CountryCode.Should().Be("PE");
    }

    [Fact]
    public void DistritosHomonimos_LlevanLaProvincia()
    {
        Geo.Place("PE020508")!.MunicipalityName.Should().Be("Huallanca (Bolognesi)");
        Geo.Place("PE021202")!.MunicipalityName.Should().Be("Huallanca (Huaylas)");
    }

    [Theory]
    [InlineData("Lima Metropolitana", "PE-LMA")]
    [InlineData("Lima", "PE-LIM")]
    [InlineData("El Callao", "PE-CAL")]
    [InlineData("Ancash", "PE-ANC")]
    [InlineData("08", "PE-CUS")]
    public void Departamento_SeReconoce(string text, string expected)
    {
        Geo.MatchSubdivision("PE", text)?.Code.Should().Be(expected);
    }

    [Fact]
    public void Distrito_SeReconocePorNombreDentroDelDepartamento()
    {
        Geo.MatchMunicipality("PE", "PE-LMA", "San Isidro")?.Code.Should().Be("PE150131");
        Geo.MatchMunicipality("PE", "PE-ARE", "Miraflores")?.Subdivision.Should().Be("PE-ARE");
    }
}
