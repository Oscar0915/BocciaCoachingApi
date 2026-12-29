using System.Text.Json;
using System.Text.Json.Serialization;

namespace BocciaCoaching.Services.Features
{
    /// <summary>
    /// ES: Funcionalidades habilitadas en un plan. Se guardan en <c>SubscriptionType.Features</c> como:
    /// <code>{ "version": 1, "features": ["coach.teams", "coach.athletes"] }</code>
    /// - Plan sin configurar (Features vacío o sin el formato) = todas habilitadas, para no romper
    ///   los planes que ya existen. En cuanto el admin guarda el plan desde el back office queda configurado.
    /// - Las funcionalidades <c>IsCore</c> siempre están habilitadas.
    /// </summary>
    public sealed class PlanFeatures
    {
        public const int CurrentVersion = 1;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
        };

        private readonly HashSet<string> _enabled;

        private PlanFeatures(bool isConfigured, IEnumerable<string> enabled, int catalogRevision = FeatureCatalog.Revision)
        {
            IsConfigured = isConfigured;
            CatalogRevision = catalogRevision;
            _enabled = new HashSet<string>(enabled, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>ES: Revisión del catálogo con la que se guardó el plan (1 si no la tiene).</summary>
        public int CatalogRevision { get; }

        /// <summary>
        /// ES: Funcionalidad agregada después de la última vez que se guardó el plan: aún no se ha
        /// decidido si va en él, así que se deja habilitada.
        /// </summary>
        public bool IsPending(string key)
            => IsConfigured && FeatureCatalog.Find(key) is { IsCore: false } f && f.Since > CatalogRevision;

        /// <summary>ES: false = plan sin matriz de funcionalidades (todas habilitadas).</summary>
        public bool IsConfigured { get; }

        public IReadOnlyCollection<string> EnabledKeys => _enabled;

        public bool IsEnabled(string key)
        {
            var feature = FeatureCatalog.Find(key);
            if (feature is null) return false;
            if (feature.IsCore || !IsConfigured) return true;
            if (feature.Since > CatalogRevision) return true; // nueva, aún sin decidir en este plan
            return _enabled.Contains(feature.Key);
        }

        /// <summary>ES: Lee el JSON del plan. Nunca lanza: un valor que no tiene el formato se trata como "sin configurar".</summary>
        public static PlanFeatures Parse(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return Unconfigured;
            try
            {
                var doc = JsonSerializer.Deserialize<Document>(json, JsonOptions);
                if (doc?.Features is null) return Unconfigured;
                return new PlanFeatures(true, doc.Features.Where(FeatureCatalog.Exists), doc.CatalogRevision ?? 1);
            }
            catch (JsonException)
            {
                return Unconfigured;
            }
        }

        /// <summary>
        /// ES: Valida y normaliza el JSON que llega al crear/editar un plan.
        /// Devuelve null si viene vacío (plan sin configurar) o el mensaje de error en <paramref name="error"/>.
        /// </summary>
        public static string? Normalize(string? json, out string? error, string? audience = null)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(json)) return null;

            Document? doc;
            try
            {
                doc = JsonSerializer.Deserialize<Document>(json, JsonOptions);
            }
            catch (JsonException)
            {
                error = "Las funcionalidades del plan deben ser un JSON con el formato { \"version\": 1, \"features\": [\"clave\", ...] }.";
                return null;
            }

            if (doc?.Features is null)
            {
                error = "Falta la lista \"features\" con las claves de las funcionalidades habilitadas.";
                return null;
            }

            var unknown = doc.Features.Where(k => !FeatureCatalog.Exists(k)).ToList();
            if (unknown.Count > 0)
            {
                error = $"Funcionalidades desconocidas: {string.Join(", ", unknown)}. Consulta GET /api/v1/features/catalog.";
                return null;
            }

            // Un plan de un solo rol no guarda funcionalidades del otro.
            return Serialize(doc.Features.Where(k => PlanAudience.Includes(audience, FeatureCatalog.Find(k)!.Role)));
        }

        /// <summary>
        /// ES: Las mismas funcionalidades que hoy da el plan, solo las del rol de <paramref name="audience"/>
        /// (las nuevas sin revisar siguen habilitadas). Un plan sin configurar sigue sin configurar.
        /// </summary>
        public static string? ForAudience(string? json, string audience)
        {
            var plan = Parse(json);
            if (!plan.IsConfigured) return null;
            return Serialize(FeatureCatalog.All
                .Where(f => PlanAudience.Includes(audience, f.Role) && plan.IsEnabled(f.Key))
                .Select(f => f.Key));
        }

        public static string Serialize(IEnumerable<string> keys)
        {
            var normalized = keys
                .Select(FeatureCatalog.Find)
                .OfType<FeatureDefinition>()
                .Where(f => !f.IsCore)
                .Select(f => f.Key)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(k => k, StringComparer.Ordinal)
                .ToList();
            return JsonSerializer.Serialize(
                new Document { Version = CurrentVersion, CatalogRevision = FeatureCatalog.Revision, Features = normalized },
                JsonOptions);
        }

        private static readonly PlanFeatures Unconfigured = new(false, []);

        private sealed class Document
        {
            [JsonPropertyName("version")]
            public int Version { get; set; } = CurrentVersion;

            /// <summary>ES: Revisión del catálogo al guardar; las funcionalidades más nuevas quedan "pendientes".</summary>
            [JsonPropertyName("catalogRevision")]
            public int? CatalogRevision { get; set; }

            [JsonPropertyName("features")]
            public List<string>? Features { get; set; }
        }
    }
}
