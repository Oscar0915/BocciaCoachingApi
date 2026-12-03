using BocciaCoaching.Models.Entities;

namespace BocciaCoaching.Utils
{
    /// <summary>
    /// Cálculo de las estadísticas de las pruebas de control de fuerza y de control de
    /// dirección. Ambas tienen 36 lanzamientos con puntaje de 0 a 5, repartidos en
    /// 12 lanzamientos por rango de distancia:
    /// corta 1.5-4 m, media 4.5-7 m y larga 7.5-10 m.
    ///
    /// Todos los porcentajes se devuelven en escala 0-100 (por ejemplo 72.5 = 72.5 %),
    /// redondeados a 2 decimales. Antes se guardaban como fracción 0-1 y el front tenía
    /// que multiplicar por 100.
    /// </summary>
    public static class StrengthStatsCalculator
    {
        public const int TotalThrows = 36;
        public const int MaxScorePerThrow = 5;
        public const int EffectiveScore = 3;

        public static bool IsShort(decimal? d) => d >= 1.5m && d <= 4m;
        public static bool IsMedium(decimal? d) => d >= 4.5m && d <= 7m;
        public static bool IsLong(decimal? d) => d >= 7.5m && d <= 10m;

        /// <summary>Porcentaje 0-100 con 2 decimales; 0 si el divisor es 0.</summary>
        public static double Percent(double value, double total) =>
            total <= 0 ? 0 : Math.Round(value * 100.0 / total, 2);

        private sealed record Result(
            double Effectiveness, double Accuracy, int Effective, int Failed,
            int ShortHits, int MediumHits, int LongHits,
            double ShortEff, double MediumEff, double LongEff,
            int ShortPoints, int MediumPoints, int LongPoints,
            double ShortAcc, double MediumAcc, double LongAcc);

        private static Result Compute(IReadOnlyList<(decimal? Distance, decimal? Score)> throws)
        {
            double Score((decimal? Distance, decimal? Score) t) => (double)(t.Score ?? 0);
            bool Hit((decimal? Distance, decimal? Score) t) => Score(t) >= EffectiveScore;

            // Se usa el número real de lanzamientos por rango (12 en la prueba estándar),
            // así una configuración distinta no produce porcentajes por encima de 100.
            var shortList = throws.Where(t => IsShort(t.Distance)).ToList();
            var mediumList = throws.Where(t => IsMedium(t.Distance)).ToList();
            var longList = throws.Where(t => IsLong(t.Distance)).ToList();

            var totalPoints = throws.Sum(Score);
            var hits = throws.Count(Hit);

            int Points(List<(decimal? Distance, decimal? Score)> l) => Convert.ToInt32(l.Sum(Score));

            return new Result(
                // "Efectividad": puntos obtenidos sobre el máximo posible (36 x 5 = 180).
                Effectiveness: Percent(totalPoints, throws.Count * MaxScorePerThrow),
                // "Precisión": lanzamientos efectivos (puntaje >= 3) sobre el total.
                Accuracy: Percent(hits, throws.Count),
                Effective: hits,
                Failed: throws.Count - hits,
                ShortHits: shortList.Count(Hit),
                MediumHits: mediumList.Count(Hit),
                LongHits: longList.Count(Hit),
                ShortEff: Percent(shortList.Count(Hit), shortList.Count),
                MediumEff: Percent(mediumList.Count(Hit), mediumList.Count),
                LongEff: Percent(longList.Count(Hit), longList.Count),
                ShortPoints: Points(shortList),
                MediumPoints: Points(mediumList),
                LongPoints: Points(longList),
                ShortAcc: Percent(shortList.Sum(Score), shortList.Count * MaxScorePerThrow),
                MediumAcc: Percent(mediumList.Sum(Score), mediumList.Count * MaxScorePerThrow),
                LongAcc: Percent(longList.Sum(Score), longList.Count * MaxScorePerThrow));
        }

        public static void Fill(StrengthStatistics s, IReadOnlyList<(decimal? Distance, decimal? Score)> throws)
        {
            var r = Compute(throws);
            s.EffectivenessPercentage = r.Effectiveness;
            s.AccuracyPercentage = r.Accuracy;
            s.EffectiveThrow = r.Effective;
            s.FailedThrow = r.Failed;
            s.ShortThrow = r.ShortHits;
            s.MediumThrow = r.MediumHits;
            s.LongThrow = r.LongHits;
            s.ShortEffectivenessPercentage = r.ShortEff;
            s.MediumEffectivenessPercentage = r.MediumEff;
            s.LongEffectivenessPercentage = r.LongEff;
            s.ShortThrowAccuracy = r.ShortPoints;
            s.MediumThrowAccuracy = r.MediumPoints;
            s.LongThrowAccuracy = r.LongPoints;
            s.ShortAccuracyPercentage = r.ShortAcc;
            s.MediumAccuracyPercentage = r.MediumAcc;
            s.LongAccuracyPercentage = r.LongAcc;
        }

        public static void Fill(DirectionStatistics s, IReadOnlyList<(decimal? Distance, decimal? Score)> throws)
        {
            var r = Compute(throws);
            s.EffectivenessPercentage = r.Effectiveness;
            s.AccuracyPercentage = r.Accuracy;
            s.EffectiveThrow = r.Effective;
            s.FailedThrow = r.Failed;
            s.ShortThrow = r.ShortHits;
            s.MediumThrow = r.MediumHits;
            s.LongThrow = r.LongHits;
            s.ShortEffectivenessPercentage = r.ShortEff;
            s.MediumEffectivenessPercentage = r.MediumEff;
            s.LongEffectivenessPercentage = r.LongEff;
            s.ShortThrowAccuracy = r.ShortPoints;
            s.MediumThrowAccuracy = r.MediumPoints;
            s.LongThrowAccuracy = r.LongPoints;
            s.ShortAccuracyPercentage = r.ShortAcc;
            s.MediumAccuracyPercentage = r.MediumAcc;
            s.LongAccuracyPercentage = r.LongAcc;
        }
    }
}
