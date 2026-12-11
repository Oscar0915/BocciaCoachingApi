using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: Nombre personalizado (definido por el administrador en el back office) de un tipo
    /// de microciclo o de mesociclo. La clave del tipo no cambia; solo el nombre visible.
    /// </summary>
    [Table("PlanningTypeName")]
    public class PlanningTypeName
    {
        [Key]
        public Guid PlanningTypeNameId { get; set; } = Guid.NewGuid();

        /// <summary>ES: micro | meso</summary>
        [MaxLength(10)]
        public string Kind { get; set; } = string.Empty;

        /// <summary>ES: Clave del tipo (ordinario, choque, acumulacion, desarrollador…).</summary>
        [MaxLength(30)]
        public string TypeKey { get; set; } = string.Empty;

        [MaxLength(60)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(300)]
        public string? Description { get; set; }

        public Guid? UpdatedById { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}

namespace BocciaCoaching.Services.Planning
{
    /// <summary>
    /// ES: Tipos base de microciclo y de mesociclo con su nombre original, y los nombres
    /// vigentes (los del back office si el administrador los cambió). Se guarda en memoria
    /// para que la planificación (nombres de mesociclos, etapas del VPM, plantillas) use
    /// siempre el nombre vigente sin consultar la base en cada cálculo.
    /// </summary>
    public static class PlanningNames
    {
        public const string Micro = "micro";
        public const string Meso = "meso";

        public sealed record TypeDef(string Key, string Name, string Description);

        public static readonly TypeDef[] MicroTypes =
        {
            new("ordinario", "Ordinario", "Carga estándar con distribución equilibrada."),
            new("choque", "Choque", "Volumen alto: días fuertes alternados con días suaves."),
            new("activacion", "Activación", "Semana previa a la competencia: volumen moderado."),
            new("estabilizacion", "Estabilización", "Consolida lo trabajado: volumen medio y técnica estable."),
            new("intensidad", "Intensidad", "Menos volumen y más intensidad: precisión y presión de juego."),
            new("competitivo", "Competitivo", "Semana de competencia."),
            new("recuperacion", "Recuperación", "Regeneración después de cargas altas o competencias."),
            new("descarga", "Descarga", "Baja el volumen para asimilar la carga."),
            new("evaluacion", "Evaluación", "Semana de pruebas y controles."),
            new("transitorio", "Transitorio", "Transición entre temporadas."),
        };

        public static readonly TypeDef[] MesoTypes =
        {
            // Planificación por bloques (ATR)
            new("acumulacion", "Acumulación", "Volumen alto: capacidades básicas y técnica de base."),
            new("transformacion", "Transformación", "Más intensidad y menos volumen: precisión y táctica."),
            new("realizacion", "Realización", "Descarga y modelación competitiva: pico de rendimiento."),
            // Planificación clásica
            new("introductorio", "Introductorio", "Adaptación y acondicionamiento base."),
            new("desarrollador", "Desarrollador", "Desarrollo de capacidades físicas y técnicas."),
            new("estabilizador", "Estabilizador", "Estabilización y consolidación de logros."),
            new("precompetitivo", "Precompetitivo", "Puesta a punto antes de la competencia."),
            new("competitivo", "Competitivo", "Mantenimiento de la forma en competencia."),
            new("recuperacion", "Recuperación", "Recuperación y regeneración física y mental."),
        };

        private static readonly ConcurrentDictionary<string, (string Name, string? Description)> Custom = new();

        private static string Key(string kind, string typeKey) => $"{kind}|{Normalize(typeKey)}";

        public static string Normalize(string? value) => (value ?? string.Empty).Trim().ToLowerInvariant()
            .Replace("á", "a").Replace("é", "e").Replace("í", "i").Replace("ó", "o").Replace("ú", "u")
            .Replace(" ", "").Replace("-", "");

        public static TypeDef? Find(string kind, string? typeKey)
        {
            var key = Normalize(typeKey);
            return (kind == Micro ? MicroTypes : MesoTypes).FirstOrDefault(t => t.Key == key);
        }

        /// <summary>ES: Nombre vigente de un tipo de microciclo ([fallback] si no es un tipo base).</summary>
        public static string MicroName(string? typeKey, string? fallback = null) => NameOf(Micro, typeKey, fallback);

        /// <summary>ES: Nombre vigente de un tipo de mesociclo ([fallback] si no es un tipo base).</summary>
        public static string MesoName(string? typeKey, string? fallback = null) => NameOf(Meso, typeKey, fallback);

        private static string NameOf(string kind, string? typeKey, string? fallback)
        {
            if (Custom.TryGetValue(Key(kind, typeKey ?? ""), out var c) && !string.IsNullOrWhiteSpace(c.Name)) return c.Name;
            return Find(kind, typeKey)?.Name ?? fallback ?? typeKey ?? string.Empty;
        }

        public static (string Name, string? Description)? CustomOf(string kind, string typeKey) =>
            Custom.TryGetValue(Key(kind, typeKey), out var c) ? c : null;

        /// <summary>ES: Reemplaza la caché con lo guardado en la base.</summary>
        public static void Load(IEnumerable<PlanningTypeNameRow> rows)
        {
            Custom.Clear();
            foreach (var r in rows)
                Custom[Key(r.Kind, r.TypeKey)] = (r.Name, r.Description);
        }

        public sealed record PlanningTypeNameRow(string Kind, string TypeKey, string Name, string? Description);
    }
}
