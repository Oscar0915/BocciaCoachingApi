namespace BocciaCoaching.Utils
{
    /// <summary>
    /// ES: Mano con la que se hace una evaluación (fuerza, dirección o SAREMAS+).
    /// <list type="bullet">
    /// <item><b>una</b>: todos los lanzamientos con una sola mano (<see cref="Right"/> o <see cref="Left"/>).</item>
    /// <item><b>ambas</b>: evaluación simultánea; el atleta lanza dos veces en cada zona, primero con la
    /// mano derecha y luego con la izquierda, así que hace el doble de lanzamientos.</item>
    /// <item><b>elegir</b> (solo SAREMAS+): ambas manos sin duplicar la prueba; antes de cada lanzamiento
    /// el entrenador elige con qué mano se hace (28 lanzamientos en total, no 56).</item>
    /// </list>
    /// Las evaluaciones anteriores a esta opción tienen la modalidad en null (una mano, sin especificar).
    /// </summary>
    public static class EvaluationHands
    {
        public const string Single = "una";
        public const string Both = "ambas";
        /// <summary>ES: Ambas manos, eligiendo la mano en cada lanzamiento (sin duplicar la prueba).</summary>
        public const string PerThrow = "elegir";
        public const string Right = "derecha";
        public const string Left = "izquierda";

        /// <summary>ES: Orden de las manos en cada zona cuando la evaluación es con ambas.</summary>
        public static readonly string[] BothOrder = { Right, Left };

        public static string? NormalizeMode(string? value) => (value ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "" => null,
            "ambas" or "both" or "simultanea" or "simultánea" => Both,
            "elegir" => PerThrow,
            "una" or "single" or "one" => Single,
            _ => "?",
        };

        public static string? NormalizeHand(string? value) => (value ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "" => null,
            "derecha" or "right" or "der" or "d" => Right,
            "izquierda" or "left" or "izq" or "i" => Left,
            _ => "?",
        };

        public static bool IsBoth(string? mode) => NormalizeMode(mode) == Both;

        /// <summary>ES: La mano se elige en cada lanzamiento.</summary>
        public static bool IsPerThrow(string? mode) => NormalizeMode(mode) == PerThrow;

        /// <summary>ES: Lanzamientos por zona: 2 con ambas manos, 1 con una.</summary>
        public static int PerZone(string? mode) => IsBoth(mode) ? 2 : 1;

        /// <summary>
        /// ES: Valida la modalidad al crear la evaluación. <paramref name="allowPerThrow"/> solo es true
        /// en SAREMAS+: fuerza y dirección no permiten elegir la mano en cada lanzamiento.
        /// </summary>
        public static (string? Mode, string? Hand, string? Error) ValidateSetup(string? mode, string? hand, bool allowPerThrow = false)
        {
            var m = NormalizeMode(mode);
            var h = NormalizeHand(hand);
            if (m == "?" || (m == PerThrow && !allowPerThrow)) return (null, null, "La modalidad de mano debe ser 'una' o 'ambas'.");
            if (h == "?") return (null, null, "La mano debe ser 'derecha' o 'izquierda'.");
            if (m is Both or PerThrow) return (m, null, null);
            if (m == null && h == null) return (null, null, null);
            return (Single, h, null);
        }

        /// <summary>
        /// ES: Mano de un lanzamiento. Con una mano es siempre la de la evaluación; con ambas la
        /// app debe indicar cuál (derecha o izquierda).
        /// </summary>
        public static (string? Hand, string? Error) ResolveThrowHand(string? evalMode, string? evalHand, string? requestHand)
        {
            if (!IsBoth(evalMode) && !IsPerThrow(evalMode)) return (NormalizeHand(evalHand) is { } h && h != "?" ? h : null, null);
            var r = NormalizeHand(requestHand);
            return r is Right or Left
                ? (r, null)
                : (null, "En la evaluación con ambas manos cada lanzamiento debe indicar la mano (derecha o izquierda).");
        }

        /// <summary>
        /// ES: true si este lanzamiento cierra la evaluación del atleta: el último de la prueba y,
        /// con ambas manos, el de la mano izquierda (la segunda en cada zona).
        /// </summary>
        public static bool IsLastThrow(int order, int total, string? evalMode, string? throwHand) =>
            order == total && (!IsBoth(evalMode) || NormalizeHand(throwHand) == Left);

        public static string Label(string? mode, string? hand) => IsBoth(mode) || IsPerThrow(mode)
            ? "Ambas manos"
            : NormalizeHand(hand) switch
            {
                Right => "Mano derecha",
                Left => "Mano izquierda",
                _ => "Una mano",
            };
    }
}
