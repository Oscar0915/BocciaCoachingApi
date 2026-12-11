using BocciaCoaching.Services.Training;
using FluentAssertions;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>ES: División de un ejercicio en tandas.</summary>
public class SessionSetsTests
{
    [Theory]
    [InlineData(100, 10, 1, new[] { 10, 10, 10, 10, 10, 10, 10, 10, 10, 10 })]
    [InlineData(32, 10, 1, new[] { 8, 8, 8, 8 })]
    [InlineData(50, 15, 1, new[] { 13, 13, 12, 12 })]
    [InlineData(8, 10, 1, new[] { 8 })]
    [InlineData(50, 0, 1, new[] { 50 })]
    [InlineData(62, 10, 2, new[] { 10, 10, 10, 8, 8, 8, 8 })]
    [InlineData(61, 10, 2, new[] { 11, 10, 10, 10, 10, 10 })]
    public void Split_ReparteParejo(int throws, int size, int unit, int[] expected)
    {
        var sets = SessionSets.Split(throws, size, unit);
        sets.Should().Equal(expected);
        sets.Sum().Should().Be(throws);
    }

    [Fact]
    public void Split_SinLanzamientos_NoTieneTandas() => SessionSets.Split(0, 10).Should().BeEmpty();
}

/// <summary>ES: Distancias lineal y diagonal a la bola blanca.</summary>
public class JackDistanceTests
{
    [Theory]
    [InlineData(420, 650, 3, 6.5, 6.7)]
    [InlineData(250, 400, 3, 4.0, 4.0)]
    [InlineData(300, 600, null, 6.0, 6.0)]
    public void Distancias(int x, int y, int? box, double linear, double diagonal)
    {
        var (l, d) = BocciaCoaching.Services.Planning.SectionSetup.JackDistances(x, y, box);
        l.Should().Be(linear);
        d.Should().Be(diagonal);
    }

    [Fact]
    public void Validate_RechazaBlancaFueraDeLaCancha()
    {
        var (_, error) = BocciaCoaching.Services.Planning.SectionSetup.Validate("individual", 3, "roja", null, null, null, 700, 300);
        error.Should().NotBeNull();
        var (values, ok) = BocciaCoaching.Services.Planning.SectionSetup.Validate("individual", 3, "roja", null, null, null, 420, 650);
        ok.Should().BeNull();
        values.Meters.Should().Be(6.7);
    }
}
