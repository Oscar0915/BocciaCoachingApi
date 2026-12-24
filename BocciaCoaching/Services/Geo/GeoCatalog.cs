using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging.Abstractions;

namespace BocciaCoaching.Services.Geo
{
    // ── Modelos del catálogo ─────────────────────────────────────────────

    /// <summary>ES: País según ISO 3166-1 (alfa-2 como código).</summary>
    public sealed class GeoCountry
    {
        public string Code { get; set; } = string.Empty;
        public string Alpha3 { get; set; } = string.Empty;
        public string Numeric { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string NameEn { get; set; } = string.Empty;
        public string Flag { get; set; } = string.Empty;
        /// <summary>ES: Cómo se llama el primer nivel en ese país (Departamento, Estado, Provincia...).</summary>
        public string? SubdivisionLabel { get; set; }
        /// <summary>ES: Tiene municipios en el catálogo (Colombia: DIVIPOLA; Brasil: IBGE; Argentina: localidades INDEC;
        /// Chile: comunas CUT; Perú: distritos INEI; Venezuela: municipios INE; México: municipios INEGI;
        /// Ecuador: cantones DPA del INEC).</summary>
        public bool HasMunicipalities { get; set; }
        /// <summary>ES: Cómo se llama el segundo nivel en ese país (Municipio, Localidad...).</summary>
        public string? MunicipalityLabel { get; set; }
    }

    /// <summary>ES: Primer nivel de la división política según ISO 3166-2 (p. ej. CO-COR).</summary>
    public sealed class GeoSubdivision
    {
        public string Code { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        /// <summary>ES: Código DANE de 2 dígitos (solo Colombia).</summary>
        public string? Dane { get; set; }
        /// <summary>ES: Código IBGE de la UF, 2 dígitos (solo Brasil).</summary>
        public string? Ibge { get; set; }
        /// <summary>ES: Código CUT de la región, 2 dígitos (solo Chile: 13 = Metropolitana).</summary>
        public string? Cut { get; set; }
        /// <summary>ES: Código INEI del departamento, 2 dígitos (solo Perú: 15 = Lima).</summary>
        public string? Inei { get; set; }
        /// <summary>ES: Código INE de la entidad federal, 2 dígitos (solo Venezuela: 01 = Distrito Capital).</summary>
        public string? Ine { get; set; }
        /// <summary>ES: Clave INEGI de la entidad, 2 dígitos (solo México: 09 = Ciudad de México).</summary>
        public string? Inegi { get; set; }
        /// <summary>ES: Código oficial de la subdivisión en su país (p. ej. "17" = Pichincha en el INEC de Ecuador).
        /// Los países que se agreguen desde ahora usan este campo en vez de uno propio.</summary>
        public string? Official { get; set; }
        /// <summary>ES: Instituto que asigna <see cref="Official"/> (INEC, INE, DGEEC...).</summary>
        public string? OfficialSource { get; set; }
    }

    /// <summary>ES: Municipio: DIVIPOLA del DANE en Colombia (5 dígitos, 23001), IBGE en Brasil (7 dígitos, 3550308),
    /// localidad censal del INDEC en Argentina (8 dígitos, 82084270 = Rosario) o comuna de Chile ("CL" + CUT de
    /// 5 dígitos, CL13101 = Santiago; el prefijo evita choques con DIVIPOLA, p. ej. 05101) o distrito de Perú
    /// ("PE" + ubigeo INEI de 6 dígitos, PE150122 = Miraflores) o municipio de Venezuela ("VE" + código INE de
    /// 4 dígitos, VE0101 = Libertador) o municipio de México ("MX" + clave INEGI de 5 dígitos, MX19039 = Monterrey) o cantón de Ecuador ("EC" + código DPA de 4 dígitos, EC0101 = Cuenca).</summary>
    public sealed class GeoMunicipality
    {
        public string Code { get; set; } = string.Empty;
        public string Subdivision { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
    }

    public sealed class GeoCatalogFile
    {
        public string Version { get; set; } = string.Empty;
        public Dictionary<string, string> Sources { get; set; } = new();
        public List<GeoCountry> Countries { get; set; } = new();
        public List<GeoSubdivision> Subdivisions { get; set; } = new();
        public List<GeoMunicipality> Municipalities { get; set; } = new();
    }

    /// <summary>ES: Ubicación validada con sus nombres para mostrar.</summary>
    public sealed class GeoPlace
    {
        public string? CountryCode { get; set; }
        public string? CountryName { get; set; }
        public string? SubdivisionCode { get; set; }
        public string? SubdivisionName { get; set; }
        public string? MunicipalityCode { get; set; }
        public string? MunicipalityName { get; set; }
        /// <summary>ES: Ciudad escrita a mano (países sin municipios en el catálogo).</summary>
        public string? City { get; set; }

        [JsonIgnore]
        public bool IsEmpty => CountryCode == null;

        /// <summary>ES: "Montería, Córdoba, Colombia".</summary>
        public string Display => string.Join(", ",
            new[] { MunicipalityName ?? City, SubdivisionName, CountryName }.Where(s => !string.IsNullOrWhiteSpace(s)));
    }

    public interface IGeoCatalog
    {
        string Version { get; }
        IReadOnlyDictionary<string, string> Sources { get; }
        IReadOnlyList<GeoCountry> Countries { get; }
        IReadOnlyList<GeoSubdivision> SubdivisionsOf(string countryCode);
        IReadOnlyList<GeoMunicipality> MunicipalitiesOf(string subdivisionCode);
        GeoCountry? Country(string? code);
        GeoSubdivision? Subdivision(string? code);
        GeoMunicipality? Municipality(string? code);
        int SubdivisionCount { get; }
        int MunicipalityCount { get; }

        /// <summary>ES: Busca un país por código (alfa-2/alfa-3) o nombre en español o inglés.</summary>
        GeoCountry? MatchCountry(string? text);
        /// <summary>ES: Busca un departamento/estado de un país por código o nombre.</summary>
        GeoSubdivision? MatchSubdivision(string? countryCode, string? text);
        /// <summary>ES: Busca un municipio por código (DIVIPOLA/IBGE) o nombre (dentro de un departamento o país).</summary>
        GeoMunicipality? MatchMunicipality(string? countryCode, string? subdivisionCode, string? text);

        /// <summary>
        /// ES: Valida los códigos y completa los niveles superiores (con el municipio se deduce el
        /// departamento y el país). Devuelve un error si los niveles no corresponden entre sí.
        /// </summary>
        (GeoPlace? Place, string? Error) Resolve(string? countryCode, string? subdivisionCode, string? municipalityCode, string? city);

        /// <summary>ES: Coincidencias de municipios y departamentos para autocompletar.</summary>
        IReadOnlyList<GeoPlace> Search(string? query, string? countryCode, int limit = 20);

        /// <summary>
        /// ES: Lugar a partir de un único código de cualquier nivel: país ("CO"), departamento
        /// ("CO-COR") o municipio ("23001" DIVIPOLA, "3550308" IBGE). Null si no existe.
        /// </summary>
        GeoPlace? Place(string? code);

        /// <summary>
        /// ES: Normaliza la ubicación de un registro. Con códigos los valida; sin códigos intenta
        /// reconocer los textos de país y región (datos viejos o apps sin actualizar).
        /// </summary>
        (GeoPlace Place, string? Error) Normalize(string? countryCode, string? subdivisionCode, string? municipalityCode,
            string? city, string? countryText = null, string? regionText = null);
    }

    /// <summary>
    /// ES: Catálogo de división política en memoria, cargado del recurso embebido
    /// <c>Data/Geo/geo-catalog.json</c>:
    /// <list type="bullet">
    /// <item>Países: ISO 3166-1 (249), con nombre en español.</item>
    /// <item>Primer nivel: ISO 3166-2 (departamentos, estados, provincias...).</item>
    /// <item>Municipios de Colombia: DIVIPOLA del DANE (1.122, incluye áreas no municipalizadas).</item>
    /// <item>Municipios de Brasil: IBGE (5.571, incluye Brasília y Fernando de Noronha).</item>
    /// <item>Localidades de Argentina: localidades censales del INDEC (3.525, código de 8 dígitos).</item>
    /// <item>Comunas de Chile: Códigos Únicos Territoriales de la SUBDERE 2018 (346, código CL + CUT).</item>
    /// <item>Distritos de Perú: ubigeo del INEI 2025 (1.891, código PE + ubigeo). Los de la provincia de Lima van en
    /// Lima Metropolitana (PE-LMA) y el resto del departamento en Lima (PE-LIM).</item>
    /// <item>Municipios de Venezuela: INE (335, código VE + entidad + municipio). El nombre lleva la capital
    /// cuando es distinta, para encontrarlos por la ciudad: "Iribarren (Barquisimeto)".</item>
    /// <item>Municipios de México: INEGI (2.478 municipios y alcaldías, código MX + entidad + municipio). Las ciudades
    /// conocidas con otro nombre van entre paréntesis: "Benito Juárez (Cancún)", "Centro (Villahermosa)".</item>
    /// <item>Cantones de Ecuador: CONALI / INEC julio 2026 (223, código EC + DPA). Quito es el Distrito Metropolitano
    /// y la ciudad va entre paréntesis cuando la cabecera se llama distinto: "Morona (Macas)".</item>
    /// <item>Desde Ecuador, cada país nuevo se genera con tools/geo/build.py y guarda el código oficial de su
    /// primer nivel en <see cref="GeoSubdivision.Official"/>.</item>
    /// </list>
    /// </summary>
    public sealed class GeoCatalog : IGeoCatalog
    {
        private readonly GeoCatalogFile _file;
        private readonly Dictionary<string, GeoCountry> _countries;
        private readonly Dictionary<string, GeoSubdivision> _subdivisions;
        private readonly Dictionary<string, GeoMunicipality> _municipalities;
        private readonly Dictionary<string, List<GeoSubdivision>> _subsByCountry;
        private readonly Dictionary<string, List<GeoMunicipality>> _munsBySub;
        private readonly Dictionary<string, GeoCountry> _countryIndex = new();

        // Formas comunes de escribir algunos países y departamentos.
        private static readonly Dictionary<string, string> CountryAliases = new()
        {
            ["eeuu"] = "US", ["ee uu"] = "US", ["usa"] = "US", ["estados unidos de america"] = "US",
            ["united states of america"] = "US", ["inglaterra"] = "GB", ["uk"] = "GB",
            ["republica dominicana"] = "DO", ["corea"] = "KR", ["holanda"] = "NL",
        };

        private static readonly Dictionary<string, string> SubdivisionAliases = new()
        {
            ["bogota"] = "CO-DC", ["bogota dc"] = "CO-DC", ["bogota d c"] = "CO-DC", ["santa fe de bogota"] = "CO-DC",
            ["distrito capital"] = "CO-DC", ["san andres"] = "CO-SAP", ["san andres y providencia"] = "CO-SAP",
            ["valle"] = "CO-VAC", ["guajira"] = "CO-LAG", ["norte santander"] = "CO-NSA",
            // Chile: nombres cortos de las regiones.
            ["region metropolitana"] = "CL-RM", ["metropolitana"] = "CL-RM", ["region metropolitana de santiago"] = "CL-RM",
            ["aysen"] = "CL-AI", ["aisen"] = "CL-AI", ["magallanes"] = "CL-MA", ["ohiggins"] = "CL-LI",
            ["libertador bernardo ohiggins"] = "CL-LI", ["araucania"] = "CL-AR", ["bio bio"] = "CL-BI",
            // Perú: Lima ciudad es Lima Metropolitana; el resto del departamento es Lima.
            ["lima metropolitana"] = "PE-LMA", ["lima metropolitana y callao"] = "PE-LMA", ["lima provincias"] = "PE-LIM",
            ["lima region"] = "PE-LIM", ["region lima"] = "PE-LIM", ["el callao"] = "PE-CAL",
            ["provincia constitucional del callao"] = "PE-CAL", ["ancash"] = "PE-ANC",
            // Venezuela.
            ["caracas"] = "VE-A", ["dtto capital"] = "VE-A", ["vargas"] = "VE-X", ["estado vargas"] = "VE-X",
            ["isla de margarita"] = "VE-O", ["margarita"] = "VE-O",
            // México.
            ["cdmx"] = "MX-CMX", ["df"] = "MX-CMX", ["distrito federal"] = "MX-CMX", ["mexico df"] = "MX-CMX",
            ["ciudad de mexico"] = "MX-CMX", ["estado de mexico"] = "MX-MEX", ["edomex"] = "MX-MEX", ["coahuila"] = "MX-COA",
            ["michoacan"] = "MX-MIC", ["veracruz"] = "MX-VER",
            // Ecuador.
            ["tsachilas"] = "EC-SD", ["santo domingo de los colorados"] = "EC-SD", ["islas galapagos"] = "EC-W",
            ["zamora"] = "EC-Z", ["morona"] = "EC-S",
            // Sedes de competencias de 2027: nombres en español y anteriores del catálogo.
            ["inglaterra"] = "GB-ENG", ["escocia"] = "GB-SCT", ["gales"] = "GB-WLS", ["irlanda del norte"] = "GB-NIR",
            ["australia oeste"] = "AU-WA", ["australia sur"] = "AU-SA", ["territorio noroeste"] = "AU-NT",
            ["azores"] = "PT-20", ["acores"] = "PT-20", ["madeira"] = "PT-30",
            ["ginebra"] = "CH-GE", ["zurich"] = "CH-ZH", ["berna"] = "CH-BE",
            ["pekin"] = "CN-BJ", ["beijing"] = "CN-BJ", ["shanghai"] = "CN-SH", ["tokio"] = "JP-13", ["tokyo"] = "JP-13",
        };

        private static IGeoCatalog? _current;

        /// <summary>
        /// ES: Instancia cargada (la registra el contenedor al arrancar). Si se usa antes (pruebas,
        /// herramientas), se crea una con el mismo recurso embebido.
        /// </summary>
        public static IGeoCatalog Current => _current ??= new GeoCatalog(NullLogger<GeoCatalog>.Instance);

        /// <summary>ES: Código de lugar válido en mayúsculas, o null si no existe en el catálogo.</summary>
        public static string? CleanCode(string? code) => Current.Place(code) is { } p
            ? p.MunicipalityCode ?? p.SubdivisionCode ?? p.CountryCode
            : null;

        /// <summary>ES: "Montería, Córdoba, Colombia" para un código de lugar, o null.</summary>
        public static string? DisplayOf(string? code) => Current.Place(code)?.Display;

        public GeoCatalog(ILogger<GeoCatalog> logger)
        {
            _file = Load();
            _countries = _file.Countries.ToDictionary(c => c.Code, StringComparer.OrdinalIgnoreCase);
            _subdivisions = _file.Subdivisions.ToDictionary(s => s.Code, StringComparer.OrdinalIgnoreCase);
            _municipalities = _file.Municipalities.ToDictionary(m => m.Code, StringComparer.OrdinalIgnoreCase);
            _subsByCountry = _file.Subdivisions.GroupBy(s => s.Country, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.OrderBy(s => s.Name, StringComparer.CurrentCulture).ToList(), StringComparer.OrdinalIgnoreCase);
            _munsBySub = _file.Municipalities.GroupBy(m => m.Subdivision, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.OrderBy(m => m.Name, StringComparer.CurrentCulture).ToList(), StringComparer.OrdinalIgnoreCase);

            foreach (var c in _file.Countries)
            {
                foreach (var key in new[] { c.Code, c.Alpha3, c.Name, c.NameEn })
                {
                    var n = Normalize(key);
                    if (n.Length > 0) _countryIndex.TryAdd(n, c);
                }
            }
            foreach (var (alias, code) in CountryAliases)
                if (_countries.TryGetValue(code, out var c)) _countryIndex.TryAdd(alias, c);

            _current = this;
            logger.LogInformation("Catálogo geográfico {Version}: {C} países, {S} subdivisiones, {M} municipios",
                _file.Version, _file.Countries.Count, _file.Subdivisions.Count, _file.Municipalities.Count);
        }

        private static GeoCatalogFile Load()
        {
            var asm = Assembly.GetExecutingAssembly();
            var name = asm.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith("geo-catalog.json", StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException("No se encontró el recurso geo-catalog.json.");
            using var stream = asm.GetManifestResourceStream(name)!;
            return JsonSerializer.Deserialize<GeoCatalogFile>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? new GeoCatalogFile();
        }

        public string Version => _file.Version;
        public IReadOnlyDictionary<string, string> Sources => _file.Sources;
        public IReadOnlyList<GeoCountry> Countries => _file.Countries;
        public int SubdivisionCount => _file.Subdivisions.Count;
        public int MunicipalityCount => _file.Municipalities.Count;

        public IReadOnlyList<GeoSubdivision> SubdivisionsOf(string countryCode) =>
            _subsByCountry.TryGetValue(countryCode ?? string.Empty, out var l) ? l : Array.Empty<GeoSubdivision>();

        public IReadOnlyList<GeoMunicipality> MunicipalitiesOf(string subdivisionCode) =>
            _munsBySub.TryGetValue(subdivisionCode ?? string.Empty, out var l) ? l : Array.Empty<GeoMunicipality>();

        public GeoCountry? Country(string? code) =>
            string.IsNullOrWhiteSpace(code) ? null : _countries.GetValueOrDefault(code.Trim());

        public GeoSubdivision? Subdivision(string? code) =>
            string.IsNullOrWhiteSpace(code) ? null : _subdivisions.GetValueOrDefault(code.Trim());

        public GeoMunicipality? Municipality(string? code) =>
            string.IsNullOrWhiteSpace(code) ? null : _municipalities.GetValueOrDefault(code.Trim());

        public GeoCountry? MatchCountry(string? text)
        {
            var n = Normalize(text);
            if (n.Length == 0) return null;
            return _countryIndex.GetValueOrDefault(n);
        }

        public GeoSubdivision? MatchSubdivision(string? countryCode, string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            var direct = Subdivision(text);
            if (direct != null && (countryCode == null || direct.Country.Equals(countryCode, StringComparison.OrdinalIgnoreCase)))
                return direct;

            var n = StripPrefixes(Normalize(text));
            if (n.Length == 0) return null;
            if (SubdivisionAliases.TryGetValue(n, out var aliasCode))
            {
                var alias = Subdivision(aliasCode);
                if (alias != null && (countryCode == null || alias.Country.Equals(countryCode, StringComparison.OrdinalIgnoreCase)))
                    return alias;
            }

            IEnumerable<GeoSubdivision> pool = countryCode != null ? SubdivisionsOf(countryCode) : _file.Subdivisions;
            var list = pool as IList<GeoSubdivision> ?? pool.ToList();
            // Código corto ("COR") o DANE ("23").
            var byShort = list.Where(s => Normalize(s.Code.Split('-').Last()) == n || s.Dane == n || s.Ibge == n || s.Cut == n || s.Inei == n || s.Ine == n || s.Inegi == n || s.Official == n).ToList();
            if (byShort.Count == 1) return byShort[0];
            var byName = list.Where(s => StripPrefixes(Normalize(s.Name)) == n).ToList();
            return byName.Count == 1 ? byName[0] : null;
        }

        public GeoMunicipality? MatchMunicipality(string? countryCode, string? subdivisionCode, string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            var direct = Municipality(text);
            if (direct != null) return direct;
            var n = Normalize(text);
            if (n.Length == 0) return null;

            IEnumerable<GeoMunicipality> pool = subdivisionCode != null
                ? MunicipalitiesOf(subdivisionCode)
                : _file.Municipalities.Where(m => countryCode == null ||
                                                  (Subdivision(m.Subdivision)?.Country.Equals(countryCode, StringComparison.OrdinalIgnoreCase) ?? false));
            var list = pool as IList<GeoMunicipality> ?? pool.ToList();
            var matches = list.Where(m => Normalize(m.Name) == n).Take(2).ToList();
            if (matches.Count == 1) return matches[0];
            if (matches.Count > 1) return null;
            // Nombre entre paréntesis: la ciudad capital ("Iribarren (Barquisimeto)") o la provincia.
            var byAlt = list.Where(m => m.Name.EndsWith(')') && m.Name.Contains('(') &&
                                        Normalize(m.Name[(m.Name.LastIndexOf('(') + 1)..^1]) == n).Take(2).ToList();
            return byAlt.Count == 1 ? byAlt[0] : null;
        }

        public (GeoPlace? Place, string? Error) Resolve(string? countryCode, string? subdivisionCode, string? municipalityCode, string? city)
        {
            countryCode = Blank(countryCode)?.ToUpperInvariant();
            subdivisionCode = Blank(subdivisionCode)?.ToUpperInvariant();
            municipalityCode = Blank(municipalityCode);
            city = Blank(city);
            if (city is { Length: > 100 }) city = city[..100];

            GeoMunicipality? mun = null;
            GeoSubdivision? sub = null;
            if (municipalityCode != null)
            {
                mun = Municipality(municipalityCode);
                if (mun == null) return (null, "El municipio, comuna o localidad no existe en el catálogo (revisa el código oficial del país).");
                if (subdivisionCode != null && !mun.Subdivision.Equals(subdivisionCode, StringComparison.OrdinalIgnoreCase))
                    return (null, "El municipio no pertenece al departamento elegido.");
                subdivisionCode = mun.Subdivision;
            }
            if (subdivisionCode != null)
            {
                sub = Subdivision(subdivisionCode);
                if (sub == null) return (null, "El departamento o estado no existe en el catálogo (ISO 3166-2).");
                if (countryCode != null && !sub.Country.Equals(countryCode, StringComparison.OrdinalIgnoreCase))
                    return (null, "El departamento o estado no pertenece al país elegido.");
                countryCode = sub.Country;
            }
            if (countryCode == null)
                return city == null ? (new GeoPlace(), null) : (null, "Elige el país de la ubicación.");

            var country = Country(countryCode);
            if (country == null) return (null, "El país no existe en el catálogo (ISO 3166-1).");

            return (new GeoPlace
            {
                CountryCode = country.Code,
                CountryName = country.Name,
                SubdivisionCode = sub?.Code,
                SubdivisionName = sub?.Name,
                MunicipalityCode = mun?.Code,
                MunicipalityName = mun?.Name,
                // Con municipio del catálogo la ciudad es el municipio.
                City = mun == null ? city : null,
            }, null);
        }

        public IReadOnlyList<GeoPlace> Search(string? query, string? countryCode, int limit = 20)
        {
            var n = Normalize(query);
            if (n.Length < 2) return Array.Empty<GeoPlace>();
            limit = Math.Clamp(limit, 1, 50);
            var result = new List<GeoPlace>();

            var subs = (countryCode != null ? SubdivisionsOf(countryCode) : _file.Subdivisions)
                .Select(s => (s, rank: Rank(Normalize(s.Name), n)))
                .Where(x => x.rank < 9)
                .OrderBy(x => x.rank).ThenBy(x => x.s.Name)
                .Select(x => x.s)
                .Take(limit);
            foreach (var s in subs)
                result.Add(new GeoPlace
                {
                    CountryCode = s.Country, CountryName = Country(s.Country)?.Name,
                    SubdivisionCode = s.Code, SubdivisionName = s.Name,
                });

            var muns = _file.Municipalities
                .Where(m => countryCode == null || (Subdivision(m.Subdivision)?.Country.Equals(countryCode, StringComparison.OrdinalIgnoreCase) ?? false))
                .Select(m => (m, rank: Rank(Normalize(m.Name), n)))
                .Where(x => x.rank < 9)
                .OrderBy(x => x.rank).ThenBy(x => x.m.Name)
                .Select(x => x.m)
                .Take(limit);
            foreach (var m in muns)
            {
                var s = Subdivision(m.Subdivision)!;
                result.Add(new GeoPlace
                {
                    CountryCode = s.Country, CountryName = Country(s.Country)?.Name,
                    SubdivisionCode = s.Code, SubdivisionName = s.Name,
                    MunicipalityCode = m.Code, MunicipalityName = m.Name,
                });
            }
            return result
                .OrderBy(p => Rank(Normalize(p.MunicipalityName ?? p.SubdivisionName ?? string.Empty), n))
                .Take(limit)
                .ToList();
        }

        /// <summary>ES: 0 igual, 1 empieza por, 2 alguna palabra empieza por, 3 contiene, 9 no coincide.
        /// También compara sin espacios ("santabarbara", "olhosdagua").</summary>
        private static int Rank(string name, string q)
        {
            if (name == q) return 0;
            if (name.StartsWith(q)) return 1;
            if (name.Contains(" " + q)) return 2;
            if (name.Contains(q)) return 3;
            var compact = name.Replace(" ", string.Empty);
            var cq = q.Replace(" ", string.Empty);
            if (compact.StartsWith(cq)) return 4;
            if (compact.Contains(cq)) return 5;
            return 9;
        }

        public GeoPlace? Place(string? code)
        {
            if (string.IsNullOrWhiteSpace(code)) return null;
            code = code.Trim();
            if (Municipality(code) != null) return Resolve(null, null, code, null).Place;
            if (Subdivision(code) != null) return Resolve(null, code, null, null).Place;
            if (Country(code) != null) return Resolve(code, null, null, null).Place;
            return null;
        }

        public (GeoPlace Place, string? Error) Normalize(string? countryCode, string? subdivisionCode, string? municipalityCode,
            string? city, string? countryText = null, string? regionText = null)
        {
            var hasCodes = !string.IsNullOrWhiteSpace(countryCode) || !string.IsNullOrWhiteSpace(subdivisionCode) ||
                           !string.IsNullOrWhiteSpace(municipalityCode);
            if (hasCodes)
            {
                var (p, e) = Resolve(countryCode, subdivisionCode, municipalityCode, city);
                return p == null ? (new GeoPlace(), e) : (p, null);
            }

            // Compatibilidad: texto libre de país y región.
            var c = MatchCountry(countryText);
            if (c == null) return (new GeoPlace { City = Blank(city) }, null);
            var s = MatchSubdivision(c.Code, regionText);
            var m = MatchMunicipality(c.Code, s?.Code, city);
            var (place, _) = Resolve(c.Code, s?.Code ?? m?.Subdivision, m?.Code, city);
            return (place ?? new GeoPlace { City = Blank(city) }, null);
        }

        // ── Utilidades ────────────────────────────────────────────────────

        private static string? Blank(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

        private static readonly string[] Prefixes =
            ["departamento del ", "departamento de ", "departamento ", "depto de ", "depto ", "estado de ", "provincia de ", "archipielago de ",
             "region de ", "region del "];

        private static string StripPrefixes(string n)
        {
            foreach (var p in Prefixes)
                if (n.StartsWith(p)) return n[p.Length..];
            return n;
        }

        /// <summary>ES: Minúsculas, sin tildes ni signos y con espacios simples.</summary>
        public static string Normalize(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            var d = text.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(d.Length);
            var space = false;
            foreach (var ch in d)
            {
                var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
                if (cat == UnicodeCategory.NonSpacingMark) continue;
                // Apóstrofos fuera ("d'Oeste" → "doeste", "Olhos-d'Água" → "olhos dagua").
                if (ch is '\'' or '\u2019' or '\u2018' or '`' or '\u00b4') continue;
                if (char.IsLetterOrDigit(ch))
                {
                    sb.Append(ch);
                    space = false;
                }
                else if (!space && sb.Length > 0)
                {
                    sb.Append(' ');
                    space = true;
                }
            }
            return sb.ToString().Trim();
        }
    }
}
