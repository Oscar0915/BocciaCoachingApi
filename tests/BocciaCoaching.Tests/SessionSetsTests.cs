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
