using BocciaCoaching.Infrastructure.Api;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Services.Geo;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BocciaCoaching.Controllers.V1
{
    /// <summary>
    /// ES: División política: países (ISO 3166-1), departamentos/estados (ISO 3166-2) y municipios
    /// de Colombia (DIVIPOLA del DANE) y de Brasil (IBGE). Es pública porque el registro también la usa.
    /// </summary>
    [Route("api/v1/geo")]
    [Tags("División política")]
    [AllowAnonymous]
    [ResponseCache(Duration = 86400, Location = ResponseCacheLocation.Any)]
    public sealed class GeoController(IGeoCatalog geo) : ApiControllerBase
    {
        /// <summary>Versión y fuentes del catálogo, con totales.</summary>
        /// Sin caché: los clientes usan la versión para invalidar lo que guardaron (?v=).
        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public ActionResult<ResponseContract<object>> Info() => FromResult(ResponseContract<object>.Ok(new
        {
            geo.Version,
            geo.Sources,
            Countries = geo.Countries.Count,
            Subdivisions = geo.SubdivisionCount,
            Municipalities = geo.MunicipalityCount,
        }));

        /// <summary>Países (ISO 3166-1) ordenados por nombre en español.</summary>
        [HttpGet("countries")]
        public ActionResult<ResponseContract<IReadOnlyList<GeoCountry>>> Countries() =>
            FromResult(ResponseContract<IReadOnlyList<GeoCountry>>.Ok(geo.Countries));

        /// <summary>Primer nivel de un país (ISO 3166-2): departamentos, estados, provincias...</summary>
        [HttpGet("countries/{countryCode}/subdivisions")]
        public ActionResult<ResponseContract<IReadOnlyList<GeoSubdivision>>> Subdivisions(string countryCode)
        {
            if (geo.Country(countryCode) == null)
                return FromResult(ResponseContract<IReadOnlyList<GeoSubdivision>>.NotFound("País no encontrado."));
            return FromResult(ResponseContract<IReadOnlyList<GeoSubdivision>>.Ok(geo.SubdivisionsOf(countryCode)));
        }

        /// <summary>Municipios de un departamento (DIVIPOLA en Colombia, IBGE en Brasil).</summary>
        [HttpGet("subdivisions/{subdivisionCode}/municipalities")]
        public ActionResult<ResponseContract<IReadOnlyList<GeoMunicipality>>> Municipalities(string subdivisionCode)
        {
            if (geo.Subdivision(subdivisionCode) == null)
                return FromResult(ResponseContract<IReadOnlyList<GeoMunicipality>>.NotFound("Departamento no encontrado."));
            return FromResult(ResponseContract<IReadOnlyList<GeoMunicipality>>.Ok(geo.MunicipalitiesOf(subdivisionCode)));
        }

        /// <summary>Autocompletar: municipios y departamentos que contienen el texto.</summary>
        [HttpGet("search")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public ActionResult<ResponseContract<IReadOnlyList<GeoPlace>>> Search(
            [FromQuery] string? q, [FromQuery] string? country, [FromQuery] int limit = 20) =>
            FromResult(ResponseContract<IReadOnlyList<GeoPlace>>.Ok(geo.Search(q, country, limit)));

        /// <summary>Valida una combinación de códigos y devuelve los nombres.</summary>
        [HttpGet("resolve")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public ActionResult<ResponseContract<GeoPlace>> Resolve(
            [FromQuery] string? country, [FromQuery] string? subdivision, [FromQuery] string? municipality, [FromQuery] string? city)
        {
            var (place, error) = geo.Resolve(country, subdivision, municipality, city);
            return FromResult(place == null
                ? ResponseContract<GeoPlace>.Invalid(error!)
                : ResponseContract<GeoPlace>.Ok(place));
        }
    }
}
