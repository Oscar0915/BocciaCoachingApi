using BocciaCoaching.Utils;
using FluentAssertions;
using Xunit;

namespace BocciaCoaching.Tests;

public class PersonNameTests
{
    [Theory]
    [InlineData("Ana", "Ana", "")]
    [InlineData("Ana González", "Ana", "González")]
    [InlineData("  ana   gonzález ", "ana", "gonzález")]
    [InlineData("Juan Pérez Gómez", "Juan", "Pérez Gómez")]
    [InlineData("María José Pérez", "María José", "Pérez")]
    [InlineData("Juan Carlos Pérez Gómez", "Juan Carlos", "Pérez Gómez")]
    [InlineData("Juan de la Cruz Pérez", "Juan", "de la Cruz Pérez")]
    [InlineData("María del Carmen Rojas", "María del Carmen", "Rojas")]
    [InlineData("Ana María de los Ríos Mejía", "Ana María", "de los Ríos Mejía")]
    [InlineData("Luis Fernando Mejía Torres Díaz", "Luis Fernando", "Mejía Torres Díaz")]
    public void Separa_nombres_y_apellidos(string full, string first, string last)
    {
        var (f, l) = PersonName.Split(full);
        f.Should().Be(first);
        l.Should().Be(last);
    }
}
