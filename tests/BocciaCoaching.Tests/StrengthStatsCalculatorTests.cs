using BocciaCoaching.Models.Entities;
using BocciaCoaching.Utils;
using FluentAssertions;
using Xunit;

namespace BocciaCoaching.Tests
{
    public class StrengthStatsCalculatorTests
    {
        // 36 lanzamientos como los de la app: 12 por rango (corta, media, larga).
        private static List<(decimal? Distance, decimal? Score)> Throws(
            int shortScore, int mediumScore, int longScore)
        {
            var list = new List<(decimal? Distance, decimal? Score)>();
            for (var i = 0; i < 12; i++) list.Add((2.5m, shortScore));
            for (var i = 0; i < 12; i++) list.Add((5.5m, mediumScore));
            for (var i = 0; i < 12; i++) list.Add((8.5m, longScore));
            return list;
        }

        [Fact]
        public void Porcentajes_en_escala_0_a_100()
        {
            var s = new StrengthStatistics();
            StrengthStatsCalculator.Fill(s, Throws(5, 3, 0));

            // (60 + 36 + 0) / 180 = 53.33 %
            s.EffectivenessPercentage.Should().Be(53.33);
            // 24 efectivos de 36 = 66.67 %
            s.AccuracyPercentage.Should().Be(66.67);
            s.EffectiveThrow.Should().Be(24);
            s.FailedThrow.Should().Be(12);

            s.ShortEffectivenessPercentage.Should().Be(100);
            s.MediumEffectivenessPercentage.Should().Be(100);
            s.LongEffectivenessPercentage.Should().Be(0);

            s.ShortAccuracyPercentage.Should().Be(100);
            s.MediumAccuracyPercentage.Should().Be(60);
            s.LongAccuracyPercentage.Should().Be(0);
        }

        [Fact]
        public void Larga_no_usa_division_entera()
        {
            var s = new StrengthStatistics();
            StrengthStatsCalculator.Fill(s, Throws(0, 0, 4));

            s.LongThrow.Should().Be(12);
            s.LongEffectivenessPercentage.Should().Be(100);
        }

        [Fact]
        public void Direccion_usa_los_mismos_rangos_que_la_app()
        {
            var s = new DirectionStatistics();
            StrengthStatsCalculator.Fill(s, Throws(3, 2, 5));

            s.ShortThrow.Should().Be(12);
            s.MediumThrow.Should().Be(0);
            s.LongThrow.Should().Be(12);
            s.AccuracyPercentage.Should().Be(66.67);
        }

        [Fact]
        public void Sin_lanzamientos_devuelve_ceros()
        {
            var s = new StrengthStatistics();
            StrengthStatsCalculator.Fill(s, new List<(decimal? Distance, decimal? Score)>());
            s.EffectivenessPercentage.Should().Be(0);
            s.AccuracyPercentage.Should().Be(0);
        }
    }
}
