using System.Text.Json;

namespace BocciaCoaching.Services.Payments
{
    /// <summary>ES: Unidades de cada moneda por 1 USD, y de cuándo es la tasa.</summary>
    public sealed record ExchangeRateTable(IReadOnlyDictionary<string, decimal> Rates, DateTime UpdatedAt)
    {
        public decimal? For(string? currency) =>
            currency is not null && Rates.TryGetValue(currency, out var rate) && rate > 0 ? rate : null;
    }

    /// <summary>ES: Moneda del país del usuario con la tasa del día. Es una referencia: los planes se cobran en dólares.</summary>
    public sealed class LocalCurrencyDto
    {
        public string Currency { get; set; } = string.Empty;
        /// <summary>ES: Unidades por 1 USD.</summary>
        public decimal Rate { get; set; }
        public DateTime UpdatedAt { get; set; }

        /// <summary>ES: Null si no se conoce el país, si usa dólares o si no hay tasa.</summary>
        public static LocalCurrencyDto? For(string? countryCode, ExchangeRateTable? table) =>
            CountryCurrency.Of(countryCode) is { } currency && currency != "USD" && table?.For(currency) is { } rate
                ? new LocalCurrencyDto { Currency = currency, Rate = rate, UpdatedAt = table.UpdatedAt }
                : null;
    }

    public interface IExchangeRates
    {
        /// <summary>ES: Tasas vigentes, o null si no se han podido consultar. Nunca lanza por la red.</summary>
        Task<ExchangeRateTable?> GetAsync(CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Tasas de open.er-api.com: gratis, sin clave, se actualizan una vez al día y permiten guardarlas.
    /// Exigen mostrar el enlace «Rates By Exchange Rate API» donde se usen (lo hace la app).
    /// </summary>
    public sealed class ExchangeRates(IHttpClientFactory http, ILogger<ExchangeRates> logger) : IExchangeRates
    {
        public const string ClientName = "exchange-rates";
        public const string Url = "https://open.er-api.com/v6/latest/USD";

        private static readonly TimeSpan Fresh = TimeSpan.FromHours(6);
        private static readonly TimeSpan Retry = TimeSpan.FromMinutes(30);
        /// <summary>ES: Una tasa más vieja ya no sirve de referencia.</summary>
        private static readonly TimeSpan MaxAge = TimeSpan.FromDays(4);

        private readonly SemaphoreSlim _lock = new(1, 1);
        private volatile ExchangeRateTable? _table;
        private DateTime _next = DateTime.MinValue;

        public async Task<ExchangeRateTable?> GetAsync(CancellationToken ct = default)
        {
            if (DateTime.UtcNow >= _next)
            {
                await _lock.WaitAsync(ct);
                try
                {
                    if (DateTime.UtcNow >= _next) await RefreshAsync();
                }
                finally { _lock.Release(); }
            }
            return _table is { } t && DateTime.UtcNow - t.UpdatedAt < MaxAge ? t : null;
        }

        private async Task RefreshAsync()
        {
            try
            {
                var json = await http.CreateClient(ClientName).GetStringAsync(Url);
                _table = Parse(json) ?? throw new JsonException("Respuesta sin tasas");
                _next = DateTime.UtcNow + Fresh;
            }
            catch (Exception ex)
            {
                // Sin tasa la app muestra solo el precio en dólares.
                logger.LogWarning(ex, "No se pudo consultar la tasa de cambio");
                _next = DateTime.UtcNow + Retry;
            }
        }

        public static ExchangeRateTable? Parse(string json)
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (!root.TryGetProperty("result", out var result) || result.GetString() != "success"
                || !root.TryGetProperty("base_code", out var from) || from.GetString() != "USD"
                || !root.TryGetProperty("rates", out var rates)) return null;
            var table = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in rates.EnumerateObject())
                if (r.Value.TryGetDecimal(out var value) && value > 0) table[r.Name] = value;
            var at = root.TryGetProperty("time_last_update_unix", out var unix) && unix.TryGetInt64(out var seconds)
                ? DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime
                : DateTime.UtcNow;
            return table.Count == 0 ? null : new ExchangeRateTable(table, at);
        }
    }

    /// <summary>ES: Moneda de curso legal de cada país (ISO 3166-1 alfa-2 → ISO 4217).</summary>
    public static class CountryCurrency
    {
        private static readonly Dictionary<string, string> ByCountry = Build(
            // América
            "COP:CO", "MXN:MX", "ARS:AR", "BRL:BR", "CLP:CL", "PEN:PE", "UYU:UY", "PYG:PY", "BOB:BO", "VES:VE",
            "CRC:CR", "GTQ:GT", "HNL:HN", "NIO:NI", "DOP:DO", "CUP:CU", "HTG:HT", "JMD:JM", "TTD:TT", "BBD:BB",
            "BSD:BS", "BZD:BZ", "GYD:GY", "SRD:SR", "AWG:AW", "BMD:BM", "KYD:KY", "CAD:CA",
            "XCD:AG,DM,GD,KN,LC,VC,AI,MS", "USD:US,EC,SV,PA,PR,VI,GU,AS,MP,TC,VG,BQ,FM,MH,PW,TL",
            // Europa
            "EUR:ES,PT,FR,DE,IT,NL,BE,LU,IE,AT,FI,GR,CY,MT,SI,SK,EE,LV,LT,HR,BG,MC,SM,VA,AD,ME,XK,GF,GP,MQ,RE,YT,PM,BL,MF",
            "GBP:GB,IM,JE,GG", "CHF:CH,LI", "SEK:SE", "NOK:NO,SJ", "DKK:DK,GL,FO", "ISK:IS", "PLN:PL", "CZK:CZ",
            "HUF:HU", "RON:RO", "RSD:RS", "ALL:AL", "MKD:MK", "BAM:BA", "MDL:MD", "UAH:UA", "BYN:BY", "RUB:RU", "TRY:TR",
            // Asia y Oceanía
            "JPY:JP", "KRW:KR", "CNY:CN", "HKD:HK", "MOP:MO", "TWD:TW", "INR:IN", "PKR:PK", "BDT:BD", "LKR:LK", "NPR:NP",
            "THB:TH", "VND:VN", "IDR:ID", "MYR:MY", "SGD:SG", "PHP:PH", "KHR:KH", "LAK:LA", "MMK:MM", "BND:BN", "MNT:MN",
            "MVR:MV", "BTN:BT", "KZT:KZ", "UZS:UZ", "KGS:KG", "TJS:TJ", "TMT:TM", "AZN:AZ", "GEL:GE", "AMD:AM",
            "ILS:IL,PS", "JOD:JO", "LBP:LB", "SYP:SY", "IQD:IQ", "IRR:IR", "SAR:SA", "AED:AE", "QAR:QA",
            "KWD:KW", "BHD:BH", "OMR:OM", "YER:YE", "AFN:AF",
            "AUD:AU,KI,NR,TV", "NZD:NZ,CK,NU,TK", "FJD:FJ", "PGK:PG", "WST:WS", "TOP:TO", "VUV:VU", "SBD:SB", "XPF:PF,NC,WF",
            // África
            "ZAR:ZA", "NAD:NA", "BWP:BW", "LSL:LS", "SZL:SZ", "MZN:MZ", "ZMW:ZM", "MWK:MW", "AOA:AO", "TZS:TZ", "KES:KE",
            "UGX:UG", "RWF:RW", "BIF:BI", "ETB:ET", "ERN:ER", "DJF:DJ", "SOS:SO", "SDG:SD", "SSP:SS", "EGP:EG", "LYD:LY",
            "TND:TN", "DZD:DZ", "MAD:MA,EH", "MRU:MR", "NGN:NG", "GHS:GH", "GMD:GM", "GNF:GN", "SLE:SL", "LRD:LR", "CVE:CV",
            "STN:ST", "CDF:CD", "MGA:MG", "MUR:MU", "SCR:SC", "KMF:KM", "SHP:SH",
            "XOF:BJ,BF,CI,GW,ML,NE,SN,TG", "XAF:CM,CF,TD,CG,GQ,GA");

        private static Dictionary<string, string> Build(params string[] groups)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var group in groups)
                foreach (var country in group[4..].Split(',', StringSplitOptions.RemoveEmptyEntries))
                    map.Add(country, group[..3]);
            return map;
        }

        public static string? Of(string? countryCode) =>
            countryCode is not null && ByCountry.TryGetValue(countryCode.Trim(), out var currency) ? currency : null;
    }
}
