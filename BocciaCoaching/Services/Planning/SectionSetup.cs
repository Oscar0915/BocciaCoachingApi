namespace BocciaCoaching.Services.Planning
{
    /// <summary>
    /// ES: Montaje de un ejercicio en la cancha: modalidad, cajón de lanzamiento, color de las
    /// bolas, distancia del objetivo y reparto de lanzamientos entre mano derecha e izquierda.
    /// Valida y normaliza los valores que llegan de la app.
    /// </summary>
    public static class SectionSetup
    {
        public const string Individual = "individual";
        public const string Pairs = "pares";
        public const string Teams = "equipos";

        public static readonly string[] Modalities = { Individual, Pairs, Teams };
        public static readonly string[] Colors = { "roja", "azul" };
        public static readonly string[] Distances = { "corta", "media", "larga" };

        /// <summary>ES: Cajones válidos por modalidad (reglamento BISFed).</summary>
        public static (int Min, int Max) BoxRange(string? modality) => Normalize(modality) switch
        {
            Pairs => (2, 5),
            Teams => (1, 6),
            _ => (3, 4),
        };

        /// <summary>ES: Cajón por defecto según modalidad y color (individual: roja 3, azul 4).</summary>
        public static int DefaultBox(string? modality, string? color)
        {
            var blue = Normalize(color) == "azul";
            return Normalize(modality) switch
            {
                Pairs => blue ? 3 : 2,
                Teams => blue ? 2 : 1,
                _ => blue ? 4 : 3,
            };
        }

        public sealed record Values(string? Modality, int? Box, string? BallColor, string? Distance, int? RightHandPercent, double? Meters = null);

        /// <summary>
        /// ES: Normaliza el montaje. Devuelve un mensaje de error si algún valor no es válido.
        /// Los valores vacíos quedan en null (sin definir).
        /// </summary>
        public static (Values Values, string? Error) Validate(
            string? modality, int? box, string? color, string? distance, int? rightHandPercent, double? meters = null)
        {
            string? m = Normalize(modality);
            if (m.Length == 0) m = null;
            else if (!Modalities.Contains(m))
                return (Empty, "La modalidad debe ser individual, pares o equipos.");

            string? c = Normalize(color);
            if (c.Length == 0) c = null;
            else if (c is "rojo" or "red") c = "roja";
            else if (c is "blue") c = "azul";
            if (c != null && !Colors.Contains(c))
                return (Empty, "El color debe ser roja o azul.");

            string? d = Normalize(distance);
            if (d.Length == 0) d = null;
            else if (!Distances.Contains(d))
                return (Empty, "La distancia debe ser corta, media o larga.");

            int? b = box is > 0 ? box : null;
            if (b != null)
            {
                var (min, max) = BoxRange(m);
                if (b < min || b > max)
                    return (Empty, $"En modalidad {m ?? Individual} el cajón debe estar entre {min} y {max}.");
            }

            int? hand = rightHandPercent;
            if (hand != null && (hand < 0 || hand > 100))
                return (Empty, "El porcentaje de la mano derecha debe estar entre 0 y 100.");

            double? meters2 = meters is > 0 ? Math.Round(meters.Value, 1) : null;
            if (meters2 is < 0.5 or > 12.5)
                return (Empty, "La distancia en metros debe estar entre 0,5 y 12,5 m.");

            return (new Values(m, b, c, d, hand, meters2), null);
        }

        private static readonly Values Empty = new(null, null, null, null, null);

        private static string Normalize(string? value) => (value ?? string.Empty).Trim().ToLowerInvariant();
    }
}
