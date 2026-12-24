using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Geo;

namespace BocciaCoaching.Services.Rankings
{
    /// <summary>ES: Una fila ya ubicada: puesto en la lista que se muestra y cambio frente a la anterior.</summary>
    public sealed record RankedEntry(RankingEntry Entry, int Position, int? Movement, bool IsNew);

    /// <summary>ES: Reglas del ranking que no necesitan base de datos: países, nombres, puestos y cambios.</summary>
    public static class RankingRules
    {
        public static readonly string[] IndividualEvents = { "bc1", "bc2", "bc3", "bc4" };
        public static readonly string[] GroupEvents = { "parejas_bc3", "parejas_bc4", "equipos" };

        /// <summary>ES: 4 individuales por 2 ramas, 2 de parejas y equipos.</summary>
        public const int TotalLists = 11;

        public static bool IsIndividual(string ev) => IndividualEvents.Contains(ev);
        public static bool IsEvent(string ev) => IsIndividual(ev) || GroupEvents.Contains(ev);

        /// <summary>
        /// ES: Códigos del Comité Olímpico Internacional que no coinciden con ISO 3166: son los que usan
        /// las listas de World Boccia (POR, GRE, NED…).
        /// </summary>
        private static readonly Dictionary<string, string> SportCodes = new(StringComparer.OrdinalIgnoreCase)
        {
            ["ALG"] = "DZ", ["ANG"] = "AO", ["ARU"] = "AW", ["BAH"] = "BS", ["BAN"] = "BD", ["BAR"] = "BB", ["BER"] = "BM",
            ["BHU"] = "BT", ["BIZ"] = "BZ", ["BOT"] = "BW", ["BRN"] = "BH", ["BUL"] = "BG", ["CAM"] = "KH", ["CHI"] = "CL",
            ["CRC"] = "CR", ["CRO"] = "HR", ["DEN"] = "DK", ["ESA"] = "SV", ["FIJ"] = "FJ", ["GER"] = "DE", ["GRE"] = "GR",
            ["GUA"] = "GT", ["HAI"] = "HT", ["HON"] = "HN", ["INA"] = "ID", ["IRI"] = "IR", ["KSA"] = "SA", ["KUW"] = "KW",
            ["LAT"] = "LV", ["LBA"] = "LY", ["MAS"] = "MY", ["MGL"] = "MN", ["MON"] = "MC", ["MYA"] = "MM", ["NED"] = "NL",
            ["NEP"] = "NP", ["NGR"] = "NG", ["NIG"] = "NE", ["OMA"] = "OM", ["PAR"] = "PY", ["PHI"] = "PH", ["PLE"] = "PS",
            ["POR"] = "PT", ["PUR"] = "PR", ["RSA"] = "ZA", ["SIN"] = "SG", ["SLO"] = "SI", ["SRI"] = "LK", ["SUD"] = "SD",
            ["SUI"] = "CH", ["TAN"] = "TZ", ["TPE"] = "TW", ["UAE"] = "AE", ["URU"] = "UY", ["VIE"] = "VN", ["ZAM"] = "ZM",
            ["ZIM"] = "ZW",
        };

        private static readonly Dictionary<string, string> SportNames = new()
        {
            ["great britain"] = "GB", ["gran bretana"] = "GB", ["chinese taipei"] = "TW", ["taipei chino"] = "TW",
            ["hong kong china"] = "HK", ["macau china"] = "MO", ["macao china"] = "MO", ["turkiye"] = "TR",
            ["korea"] = "KR", ["republic of korea"] = "KR", ["south korea"] = "KR", ["czech republic"] = "CZ",
            ["republica checa"] = "CZ", ["ir iran"] = "IR", ["islamic republic of iran"] = "IR",
        };

        public static GeoCountry? Country(string? text)
        {
            var t = (text ?? "").Trim();
            if (t.Length == 0) return null;
            if (SportCodes.TryGetValue(t, out var code)) return GeoCatalog.Current.Country(code);
            if (SportNames.TryGetValue(GeoCatalog.Normalize(t), out var named)) return GeoCatalog.Current.Country(named);
            return GeoCatalog.Current.MatchCountry(t);
        }

        /// <summary>ES: Palabras del nombre sin tildes: las listas suelen traer "APELLIDO Nombre".</summary>
        private static string[] Words(string? name)
            => GeoCatalog.Normalize(name).Split(' ', StringSplitOptions.RemoveEmptyEntries);

        /// <summary>ES: Identifica una fila entre publicaciones, sin importar el orden de nombre y apellido.</summary>
        public static string Key(RankingEntry e)
            => string.Join(' ', Words(e.Name).OrderBy(w => w, StringComparer.Ordinal)) + "|" + (e.CountryCode ?? "");

        /// <summary>
        /// ES: El nombre de la lista puede ser el de la cuenta: coinciden al menos dos palabras y todas las
        /// del más corto están en el más largo ("RÍOS Mariana" ↔ "Mariana Ríos Duarte").
        /// </summary>
        public static bool SamePerson(string? listed, string? account)
        {
            var a = Words(listed).Distinct().ToArray();
            var b = Words(account).Distinct().ToArray();
            var (small, big) = a.Length <= b.Length ? (a, b) : (b, a);
            return small.Length >= 2 && small.All(big.Contains);
        }

        public static string? BranchOf(string? gender) => (gender ?? "").Trim().ToLowerInvariant() switch
        {
            "femenino" or "femenina" => "femenina",
            "masculino" or "masculina" => "masculina",
            _ => null,
        };

        public static string? EventOf(string? category)
        {
            var c = (category ?? "").Trim().ToLowerInvariant();
            return IndividualEvents.Contains(c) ? c : null;
        }

        /// <summary>
        /// ES: Ordena la lista y calcula el cambio de puesto frente a la publicación anterior. Con
        /// <paramref name="onlyCountry"/> deja solo ese país y vuelve a numerar respetando los empates.
        /// </summary>
        public static List<RankedEntry> Rank(IEnumerable<RankingEntry> current, IReadOnlyCollection<RankingEntry>? previous, string? onlyCountry = null)
        {
            var before = new Dictionary<string, int>();
            var beforeUser = new Dictionary<Guid, int>();
            if (previous != null)
                foreach (var (entry, position) in Number(previous, onlyCountry))
                {
                    before.TryAdd(Key(entry), position);
                    if (entry.LinkedUserId is { } user) beforeUser.TryAdd(user, position);
                }
            return Number(current, onlyCountry).Select(x =>
            {
                int? old = x.Entry.LinkedUserId is { } user && beforeUser.TryGetValue(user, out var byUser) ? byUser
                    : before.TryGetValue(Key(x.Entry), out var byName) ? byName : null;
                return new RankedEntry(x.Entry, x.Position, old - x.Position, previous is { Count: > 0 } && old == null);
            }).ToList();
        }

        private static List<(RankingEntry Entry, int Position)> Number(IEnumerable<RankingEntry> entries, string? onlyCountry)
        {
            var sorted = entries.Where(e => onlyCountry == null || e.CountryCode == onlyCountry)
                .OrderBy(e => e.Position).ThenBy(e => e.SortOrder).ToList();
            if (onlyCountry == null) return sorted.Select(e => (e, e.Position)).ToList();
            var result = new List<(RankingEntry, int)>();
            for (var i = 0; i < sorted.Count; i++)
                result.Add((sorted[i], i > 0 && sorted[i].Position == sorted[i - 1].Position ? result[i - 1].Item2 : i + 1));
            return result;
        }
    }
}
