using System.Text.RegularExpressions;

namespace BocciaCoaching.Utils
{
    /// <summary>
    /// ES: Hora programada de una sesión ("HH:mm"). Un atleta puede tener varias sesiones el mismo día;
    /// se ordenan por esta hora (las que no tienen van al final) y luego por la fecha de creación.
    /// </summary>
    public static partial class SessionTime
    {
        [GeneratedRegex(@"^([01]?\d|2[0-3])[:.h]?([0-5]\d)?$")]
        private static partial Regex Pattern();

        /// <summary>ES: "8:00", "08:00", "8.30", "8h" → "08:00", "08:30"... Null si no es una hora válida.</summary>
        public static string? Normalize(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            var m = Pattern().Match(value.Trim().ToLowerInvariant());
            if (!m.Success) return null;
            var h = int.Parse(m.Groups[1].Value);
            var min = m.Groups[2].Success && m.Groups[2].Value.Length > 0 ? int.Parse(m.Groups[2].Value) : 0;
            return $"{h:00}:{min:00}";
        }

        public static bool IsValid(string? value) => Normalize(value) != null;

        /// <summary>ES: Clave para ordenar: las sesiones sin hora van después de las que la tienen.</summary>
        public static string SortKey(string? value) => Normalize(value) ?? "99:99";
    }
}
