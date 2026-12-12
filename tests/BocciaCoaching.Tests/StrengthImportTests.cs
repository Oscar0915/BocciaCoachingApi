using BocciaCoaching.Models.DTO.AssessStrength;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Utils;
using FluentAssertions;
using Xunit;

namespace BocciaCoaching.Tests
{
    /// <summary>ES: Carga de la planilla "CONTROL FUERZA" (datos reales de 1._W_31_07_26.xlsx).</summary>
    public class StrengthImportTests
    {
        private static readonly int[] Boxes = { 8, 3, 16, 11, 4, 15, 12, 1, 18, 7, 2, 13, 10, 5, 14, 9, 6, 17, 12, 5, 18, 11, 2, 17, 8, 1, 14, 7, 4, 15, 10, 3, 16, 9, 6, 13 };
        private static readonly decimal[] Distances = { 5, 2.5m, 9, 6.5m, 3, 8.5m, 7, 1.5m, 10, 4.5m, 2, 7.5m, 6, 3.5m, 8, 5.5m, 4, 9.5m, 7, 3.5m, 10, 6.5m, 2, 9.5m, 5, 1.5m, 8, 4.5m, 3, 8.5m, 6, 2.5m, 9, 5.5m, 4, 7.5m };
        private static readonly int[] Scores = { 0, 0, 0, 0, 0, 0, 0, 2, 0, 0, 0, 4, 2, 0, 0, 2, 3, 1, 0, 0, 0, 0, 5, 0, 0, 5, 0, 2, 3, 0, 0, 4, 0, 0, 2, 3 };
        private static readonly int[] Deviations = { 3, 1, 0, 0, 0, 1, 0, 3, 0, 2, 5, 0, 0, 3, 0, 0, 0, 2, 0, 0, 0, 0, 4, 0, 1, 5, 0, 0, 0, 0, 0, 0, 0, 0, 3, 1 };

        private static ImportStrengthEvaluationDto Sheet() => new()
        {
            TeamId = Guid.NewGuid(),
            AthleteId = Guid.NewGuid(),
            EvaluationDate = new DateTime(2026, 7, 31),
            FileName = "1._W_31_07_26.xlsx",
            Throws = Enumerable.Range(0, 36).Select(i => new ImportStrengthThrowDto
            {
                ThrowOrder = i + 1,
                BoxNumber = Boxes[i],
                TargetDistance = Distances[i],
                ScoreObtained = Scores[i],
                Deviation = Deviations[i],
            }).ToList(),
        };

        private static readonly DateTime Today = new(2026, 12, 12);

        [Fact]
        public void La_planilla_real_es_valida_y_da_las_mismas_cifras_que_el_excel()
        {
            var dto = Sheet();
            StrengthImport.Validate(dto, Today).Should().BeNull();

            var s = new StrengthStatistics();
            StrengthStatsCalculator.Fill(s, dto.Throws.Select(t => ((decimal?)t.TargetDistance, (decimal?)t.ScoreObtained)).ToList());

            // El Excel: 7 aciertos (calificación >= 3), 29 fallados, 38 puntos.
            s.EffectiveThrow.Should().Be(7);
            s.FailedThrow.Should().Be(29);
            s.AccuracyPercentage.Should().Be(19.44);      // 7 / 36
            s.EffectivenessPercentage.Should().Be(21.11); // 38 / 180
        }

        [Fact]
        public void Rechaza_cargas_incompletas_o_fuera_de_rango()
        {
            var faltan = Sheet(); faltan.Throws.RemoveAt(35);
            StrengthImport.Validate(faltan, Today).Should().Contain("36 lanzamientos");

            var cajon = Sheet(); cajon.Throws[0].BoxNumber = 19;
            StrengthImport.Validate(cajon, Today).Should().Contain("cajón");

            var nota = Sheet(); nota.Throws[3].ScoreObtained = 6;
            StrengthImport.Validate(nota, Today).Should().Contain("Lanzamiento 4");

            var desv = Sheet(); desv.Throws[0].Deviation = -6;
            StrengthImport.Validate(desv, Today).Should().Contain("desviación");

            var futura = Sheet(); futura.EvaluationDate = Today.AddDays(1);
            StrengthImport.Validate(futura, Today).Should().Contain("futura");

            var sinAtleta = Sheet(); sinAtleta.AthleteId = Guid.Empty;
            StrengthImport.Validate(sinAtleta, Today).Should().Contain("atleta");
        }

        [Fact]
        public void Acepta_el_formato_anterior_de_34_lanzamientos_sin_cajon()
        {
            // Datos reales de Sep_23_BC4_EUCLIDES_GRISALES.xlsx.
            decimal[] dist = { 7, 3, 5, 1.5m, 9.5m, 4, 8, 2, 6, 7.5m, 3.5m, 6.5m, 9, 4.5m, 2.5m, 7, 1.5m, 5.5m, 8.5m, 3.5m, 5, 8, 2, 5.5m, 9.5m, 3, 4.5m, 7.5m, 2.5m, 6, 9, 4, 8.5m, 6.5m };
            int[] notas = { 0, 1, 3, 4, 0, 5, 2, 4, 0, 0, 5, 0, 1, 4, 2, 2, 5, 4, 0, 4, 4, 0, 5, 4, 0, 3, 4, 0, 4, 2, 1, 4, 4, 3 };
            var dto = Sheet();
            dto.Throws = Enumerable.Range(0, 34).Select(i => new ImportStrengthThrowDto
            {
                ThrowOrder = i + 1,
                BoxNumber = 0,
                TargetDistance = dist[i],
                ScoreObtained = notas[i],
            }).ToList();
            StrengthImport.Validate(dto, Today).Should().BeNull();

            var s = new StrengthStatistics();
            StrengthStatsCalculator.Fill(s, dto.Throws.Select(t => ((decimal?)t.TargetDistance, (decimal?)t.ScoreObtained)).ToList());
            // Igual que el Excel: 18 aciertos de 34 y 84 de 170 puntos; largos 1 de 10.
            s.EffectiveThrow.Should().Be(18);
            s.AccuracyPercentage.Should().Be(52.94);
            s.EffectivenessPercentage.Should().Be(49.41);
            s.ShortEffectivenessPercentage.Should().Be(83.33);
            s.MediumEffectivenessPercentage.Should().Be(58.33);
            s.LongEffectivenessPercentage.Should().Be(10);

            dto.Throws.RemoveAt(33);
            StrengthImport.Validate(dto, Today).Should().Contain("34 (formato anterior)");
        }

        [Fact]
        public void Desviacion_negativa_y_sin_medir_son_validas()
        {
            var dto = Sheet();
            dto.Throws[0].Deviation = -5;
            dto.Throws[1].Deviation = null;
            StrengthImport.Validate(dto, Today).Should().BeNull();
        }

        [Fact]
        public void Detecta_la_misma_prueba_ya_cargada()
        {
            var dto = Sheet();
            var existente = dto.Throws.Select(t => (t.ThrowOrder, (decimal?)t.ScoreObtained)).Reverse().ToList();
            StrengthImport.SameScores(existente, dto.Throws).Should().BeTrue();

            existente[0] = (existente[0].Item1, 4m);
            StrengthImport.SameScores(existente, dto.Throws).Should().BeFalse();
        }

        [Fact]
        public void Descripcion_por_defecto_usa_el_nombre_del_archivo()
        {
            StrengthImport.DefaultDescription("1._W_31_07_26.xlsx").Should().Be("Importada desde Excel (1._W_31_07_26)");
            StrengthImport.DefaultDescription(null).Should().Be("Importada desde Excel");
        }
    }
}
