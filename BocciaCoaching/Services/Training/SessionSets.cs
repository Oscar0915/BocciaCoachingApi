namespace BocciaCoaching.Services.Training
{
    /// <summary>
    /// ES: Divide los lanzamientos de un ejercicio en tandas. Si no da exacto se reparte parejo:
    /// 100 de a 10 = 10 tandas de 10; 32 de a 10 = 4 tandas de 8; 50 de a 15 = 4 tandas de 13, 13, 12 y 12.
    /// En el 2x1 cada repetición son dos lanzamientos, así que las tandas quedan pares (unit = 2).
    /// </summary>
    public static class SessionSets
    {
        public const int MaxSize = 100;

        public static IReadOnlyList<int> Split(int throws, int size, int unit = 1)
        {
            if (throws <= 0) return Array.Empty<int>();
            unit = unit < 1 ? 1 : unit;
            if (size <= 0 || throws <= size) return new[] { throws };

            // Se reparten unidades (lanzamientos, o pares en el 2x1) y lo que sobre va a la primera tanda.
            var units = throws / unit;
            var leftover = throws - units * unit;
            var perSet = Math.Max(1, size / unit);
            var count = (units + perSet - 1) / perSet;
            if (count <= 1) return new[] { throws };

            var result = new int[count];
            var baseUnits = units / count;
            var extra = units % count;
            for (var i = 0; i < count; i++)
                result[i] = (baseUnits + (i < extra ? 1 : 0)) * unit;
            result[0] += leftover;
            return result;
        }
    }
}
