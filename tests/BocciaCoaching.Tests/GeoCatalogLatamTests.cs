using System.Text.RegularExpressions;
using BocciaCoaching.Services.Geo;
using FluentAssertions;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>
/// ES: Tabla única de la división política (Latinoamérica y sedes de competencias de 2027). Al agregar un país con
/// tools/geo/build.py basta con sumar una fila en cada tabla (total, código y ciudad).
/// </summary>
public class GeoCatalogLatamTests
{
    private static IGeoCatalog Geo => GeoCatalog.Current;

    /// <summary>ES: Misma expresión que usa la app (lib/core/services/geo_service.dart).</summary>
    private static readonly Regex AppMunicipalityCode = new(@"^(\d{5}(\d{2,3})?|[A-Z]{2}\d{3,7})$");

    private static readonly Dictionary<string, Regex> LegacyCodes = new()
    {
        ["CO"] = new Regex(@"^\d{5}$"),
        ["BR"] = new Regex(@"^\d{7}$"),
        ["AR"] = new Regex(@"^\d{8}$"),
    };

    [Theory]
    [InlineData("CO", 1122, "Municipio")]
    [InlineData("BR", 5571, "Municipio")]
    [InlineData("AR", 3525, "Localidad")]
    [InlineData("CL", 346, "Comuna")]
    [InlineData("PE", 1891, "Distrito")]
    [InlineData("VE", 335, "Municipio")]
    [InlineData("MX", 2478, "Municipio")]
    [InlineData("EC", 223, "Cantón")]
    // Sedes de competencias de World Boccia en 2027.
    [InlineData("CA", 5161, "Municipio")]
    [InlineData("GB", 361, "Autoridad local")]
    [InlineData("FI", 308, "Municipio")]
    [InlineData("PT", 308, "Municipio")]
    [InlineData("ZA", 213, "Municipio")]
    [InlineData("PL", 2479, "Gmina")]
    [InlineData("CH", 2110, "Municipio")]
    [InlineData("CN", 2852, "Condado")]
    [InlineData("AU", 544, "Municipio")]
    [InlineData("JP", 1741, "Municipio")]
    [InlineData("IN", 790, "Distrito")]
    public void Pais_TieneSusMunicipios(string country, int total, string label)
    {
        var c = Geo.Country(country);
        c.Should().NotBeNull();
        c!.HasMunicipalities.Should().BeTrue();
        c.MunicipalityLabel.Should().Be(label);
        Geo.SubdivisionsOf(country).Sum(s => Geo.MunicipalitiesOf(s.Code).Count).Should().Be(total);
    }

    [Theory]
    [InlineData("23001", "Montería", "CO-COR")]
    [InlineData("3550308", "São Paulo", "BR-SP")]
    [InlineData("82084270", "Rosario", "AR-S")]
    [InlineData("CL13101", "Santiago", "CL-RM")]
    [InlineData("PE150101", "Lima", "PE-LMA")]
    [InlineData("VE0101", "Libertador (Caracas)", "VE-A")]
    [InlineData("MX19039", "Monterrey", "MX-NLE")]
    [InlineData("EC1701", "Quito", "EC-P")]
    [InlineData("CA2466023", "Montréal", "CA-QC")]
    [InlineData("GB108012", "Liverpool", "GB-ENG")]
    [InlineData("FI091", "Helsinki", "FI-18")]
    [InlineData("PT1313", "Póvoa de Varzim", "PT-13")]
    [InlineData("ZA1001", "City of Cape Town", "ZA-WC")]
    [InlineData("PL306401", "Poznań", "PL-30")]
    [InlineData("CH6621", "Genève", "CH-GE")]
    [InlineData("CN110101", "Dongcheng", "CN-BJ")]
    [InlineData("AU89399", "Unincorporated ACT (Canberra)", "AU-ACT")]
    [InlineData("JP13101", "Chiyoda", "JP-13")]
    [InlineData("IN438", "Ahmedabad", "IN-GJ")]
    public void Municipio_SeResuelvePorCodigo(string code, string name, string subdivision)
    {
        var place = Geo.Place(code);
        place.Should().NotBeNull();
        place!.MunicipalityName.Should().Be(name);
        place.SubdivisionCode.Should().Be(subdivision);
        place.CountryCode.Should().Be(subdivision[..2]);
    }

    [Theory]
    [InlineData("CO", "CO-COR", "Monteria", "23001")]
    [InlineData("CL", "CL-RM", "Ñuñoa", "CL13120")]
    [InlineData("PE", "PE-LMA", "San Isidro", "PE150131")]
    [InlineData("VE", "VE-A", "Caracas", "VE0101")]
    [InlineData("MX", "MX-ROO", "Cancún", "MX23005")]
    [InlineData("EC", "EC-S", "Macas", "EC1401")]
    [InlineData("CA", "CA-QC", "Montreal", "CA2466023")]
    [InlineData("GB", "GB-ENG", "Liverpool", "GB108012")]
    [InlineData("PT", "PT-13", "Povoa de Varzim", "PT1313")]
    [InlineData("CH", "CH-GE", "Geneve", "CH6621")]
    public void Municipio_SeEncuentraPorNombreOCiudad(string country, string subdivision, string text, string code)
    {
        Geo.MatchMunicipality(country, subdivision, text)?.Code.Should().Be(code);
    }

    /// <summary>ES: Los países agregados con tools/geo/build.py se reconocen por el código oficial de su primer nivel.</summary>
    [Theory]
    [InlineData("EC", "17", "EC-P")]
    [InlineData("EC", "09", "EC-G")]
    [InlineData("EC", "Tsáchilas", "EC-SD")]
    public void Subdivision_SeReconocePorCodigoOficial(string country, string text, string expected)
    {
        Geo.MatchSubdivision(country, text)?.Code.Should().Be(expected);
    }

    [Fact]
    public void Ecuador_IncluyeLosCantonesNuevosYExcluyeLasZonasEnEstudio()
    {
        Geo.Place("EC1413")?.MunicipalityName.Should().Be("Sevilla Don Bosco");
        Geo.Place("EC0809")?.MunicipalityName.Should().Be("Borbón");
        Geo.Municipality("EC1390").Should().BeNull();
        Geo.MunicipalitiesOf("EC-G").Should().HaveCount(25);
        Geo.Subdivision("EC-P")!.OfficialSource.Should().Be("INEC");
    }

    [Fact]
    public void Catalogo_CodigosYNombresSonConsistentes()
    {
        var seen = new HashSet<string>();
        foreach (var country in Geo.Countries.Where(c => c.HasMunicipalities))
        {
            country.MunicipalityLabel.Should().NotBeNullOrWhiteSpace($"{country.Code} necesita municipalityLabel");
            var rule = LegacyCodes.TryGetValue(country.Code, out var legacy)
                ? legacy
                : new Regex($"^{country.Code}\\d{{3,7}}$");
            var total = 0;

            foreach (var sub in Geo.SubdivisionsOf(country.Code))
            {
                var names = new HashSet<string>();
                foreach (var m in Geo.MunicipalitiesOf(sub.Code))
                {
                    total++;
                    seen.Add(m.Code).Should().BeTrue($"el código {m.Code} está repetido");
                    rule.IsMatch(m.Code).Should().BeTrue($"{m.Code} no sigue el formato de {country.Code}");
                    AppMunicipalityCode.IsMatch(m.Code).Should().BeTrue($"la app no reconoce {m.Code}");
                    names.Add(GeoCatalog.Normalize(m.Name)).Should().BeTrue($"{sub.Code} repite el nombre {m.Name}");
                    Geo.Municipality(m.Code)?.Subdivision.Should().Be(sub.Code);
                }
            }

            total.Should().BePositive($"{country.Code} dice tener municipios");
        }
    }
}
