using BocciaCoaching.Services.Planning;
using FluentAssertions;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>ES: Rendimiento por distancia para sortear la blanca donde el atleta rinde menos.</summary>
public class DistanceProfileTests
{
    [Fact]
    public void Groups_by_half_meter_and_orders_weakest_first()
    {
        var throws = new List<(decimal?, decimal?)>
        {
            (2.5m, 5), (2.5m, 4),          // 90 %
            (6.0m, 2), (6.0m, 3), (6.1m, 1), // 6 m: 40 %
            (8.5m, 1), (8.5m, 0),          // 10 %
            (9.0m, 0),                     // un solo lanzamiento: no cuenta como débil
            (null, 3), (4.0m, null),       // sin datos
        };
        var p = EffectivenessService.BuildDistanceProfile(throws);

        p.Points.Select(x => x.Meters).Should().Equal(2.5, 6.0, 8.5, 9.0);
        p.Points.Single(x => x.Meters == 6.0).Throws.Should().Be(3);
        p.Points.Single(x => x.Meters == 6.0).Percent.Should().Be(40);
        p.Points.Single(x => x.Meters == 6.0).HitPercent.Should().BeApproximately(33.33, 0.01);
        p.Weakest.Should().Equal(8.5, 6.0, 2.5);
    }

    [Fact]
    public void Empty_without_evaluations()
    {
        var p = EffectivenessService.BuildDistanceProfile(new List<(decimal?, decimal?)>());
        p.Points.Should().BeEmpty();
        p.Weakest.Should().BeEmpty();
    }
}
