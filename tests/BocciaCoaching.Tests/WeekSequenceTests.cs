using BocciaCoaching.Models.DTO.Planning;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Planning;
using FluentAssertions;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>ES: Semana por secuencia: Día 1, Día 2… y la secuencia corre con un festivo.</summary>
public class WeekSequenceTests
{
    private static List<MicroPlanDayDto> Week(params int[] throws)
    {
        var keys = new[] { "lunes", "martes", "miercoles", "jueves", "viernes", "sabado" };
        return throws.Select((t, i) => new MicroPlanDayDto
        {
            Day = keys[i], Label = keys[i], Throws = t, Percent = t / 400.0,
            Components = new() { new MicroPlanComponentDto { Key = "propulsion", Throws = t } },
        }).ToList();
    }

    private static Dictionary<string, MicrocycleDayMark> Marks(string day, string kind) =>
        new() { [day] = new MicrocycleDayMark { DayOfWeek = day, Kind = kind } };

    [Fact]
    public void SinMarcas_NumeraLosDiasDeEntrenamiento()
    {
        var days = Week(400, 280, 0, 340, 220, 0);
        MicroPlanService.ApplySequence(days, new Dictionary<string, MicrocycleDayMark>()).Should().BeEmpty();
        days.Select(d => d.Sequence).Should().Equal(1, 2, null, 3, 4, null);
        days.Select(d => d.Throws).Should().Equal(400, 280, 0, 340, 220, 0);
    }

    [Fact]
    public void Festivo_LaSecuenciaCorreYElUltimoNoCabe()
    {
        var days = Week(400, 280, 0, 340, 220, 0);
        var notes = MicroPlanService.ApplySequence(days, Marks("lunes", MicrocycleDayMark.Holiday));
        // El Día 1 (400) pasa al martes, el Día 2 al jueves, el Día 3 al viernes; el Día 4 no cabe.
        days.Select(d => d.Throws).Should().Equal(0, 400, 0, 280, 340, 0);
        days.Select(d => d.Sequence).Should().Equal(null, 1, null, 2, 3, null);
        days[0].Mark.Should().Be(MicrocycleDayMark.Holiday);
        notes.Should().ContainSingle().Which.Should().Contain("Día 4");
    }

    [Fact]
    public void PartidoSimulado_DejaElDiaSinTandas()
    {
        var days = Week(400, 280, 0, 340, 220, 0);
        MicroPlanService.ApplySequence(days, Marks("jueves", MicrocycleDayMark.SimulatedMatch)).Should().BeEmpty();
        days[3].Throws.Should().Be(0);
        days[3].Mark.Should().Be(MicrocycleDayMark.SimulatedMatch);
        days[4].Sequence.Should().Be(4);
        days[4].Throws.Should().Be(220);
    }
}
