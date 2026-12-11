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

        public sealed record Values(string? Modality, int? Box, string? BallColor, string? Distance, int? RightHandPercent,
            double? Meters = null, int? JackX = null, int? JackY = null);

        /// <summary>ES: Cancha de 6 m de ancho; la zona de juego mide 10 m desde la línea de lanzamiento.</summary>
        public const int CourtWidthCm = 600;
        public const int PlayLengthCm = 1000;

        /// <summary>
        /// ES: Distancias a la bola blanca, en metros. Lineal: desde la línea de lanzamiento (la
        /// coordenada de la blanca). Diagonal: el recorrido real desde el centro del cajón (o del
        /// centro de la cancha si no hay cajón) hasta la blanca.
        /// </summary>
        public static (double Linear, double Diagonal) JackDistances(int jackX, int jackY, int? box)
        {
            var fromX = box is >= 1 and <= 6 ? (box.Value - 0.5) * 100 : CourtWidthCm / 2.0;
            var dx = jackX - fromX;
            return (Math.Round(jackY / 100.0, 1), Math.Round(Math.Sqrt(dx * dx + jackY * 1.0 * jackY) / 100.0, 1));
        }

        /// <summary>
        /// ES: Normaliza el montaje. Devuelve un mensaje de error si algún valor no es válido.
        /// Los valores vacíos quedan en null (sin definir).
        /// </summary>
        public static (Values Values, string? Error) Validate(
            string? modality, int? box, string? color, string? distance, int? rightHandPercent, double? meters = null,
            int? jackX = null, int? jackY = null)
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

            // Blanca en la cuadrícula (cm). Se guardan juntas o ninguna.
            int? jx = null, jy = null;
            if (jackX != null || jackY != null)
            {
                if (jackX is null || jackY is null)
                    return (Empty, "La posición de la blanca necesita las dos coordenadas.");
                if (jackX < 0 || jackX > CourtWidthCm || jackY <= 0 || jackY > PlayLengthCm)
                    return (Empty, "La blanca debe quedar dentro de la cancha (6 m de ancho y 10 m de largo).");
                jx = jackX;
                jy = jackY;
                // La distancia de trabajo es el recorrido real (diagonal) hasta la blanca.
                meters2 ??= Math.Clamp(JackDistances(jx.Value, jy.Value, b).Diagonal, 0.5, 12.5);
            }

            return (new Values(m, b, c, d, hand, meters2, jx, jy), null);
        }

        private static readonly Values Empty = new(null, null, null, null, null);

        private static string Normalize(string? value) => (value ?? string.Empty).Trim().ToLowerInvariant();
    }
}
