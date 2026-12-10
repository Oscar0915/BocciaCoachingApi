using BocciaCoaching.Services.Feed;
using FluentAssertions;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>ES: Reglas de texto de la comunidad: etiquetas (#) y menciones (@).</summary>
public class FeedTextTests
{
    [Theory]
    [InlineData("#BC3", "bc3")]
    [InlineData("SelecciónAntioquia", "seleccionantioquia")]
    [InlineData("  #Nacional_2027 ", "nacional_2027")]
    [InlineData("#bc3 parejas", "bc3")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void Key_NormalizaSinNumeralTildesNiMayusculas(string? raw, string expected)
    {
        FeedText.Key(raw).Should().Be(expected);
    }

    [Fact]
    public void Tags_ExtraeSinRepetirYConservaComoSeEscribio()
    {
        var tags = FeedText.Tags("Gran día #BC3 con la #SelecciónAntioquia. #bc3 otra vez, (#Entrenamiento)");

        tags.Select(t => t.Key).Should().Equal("bc3", "seleccionantioquia", "entrenamiento");
        tags.Select(t => t.Display).Should().Equal("BC3", "SelecciónAntioquia", "Entrenamiento");
    }

    [Theory]
    [InlineData("Quedamos #1 del torneo")]            // un solo carácter
    [InlineData("Puesto #2027")]                      // solo números
    [InlineData("https://ejemplo.com/pagina#seccion")] // ancla de un enlace
    [InlineData("correo#etiqueta")]                   // pegada a una palabra
    [InlineData("Sin etiquetas")]
    public void Tags_IgnoraLoQueNoEsEtiqueta(string text)
    {
        FeedText.Tags(text).Should().BeEmpty();
    }

    [Fact]
    public void Tags_RespetaElMaximoPorPublicacion()
    {
        var text = string.Join(" ", Enumerable.Range(1, 30).Select(i => $"#tag{i}"));

        FeedText.Tags(text).Should().HaveCount(FeedText.MaxTagsPerPost);
    }

    [Theory]
    [InlineData("Felicitaciones a @Laura Gómez por su oro", "Laura Gómez", true)]
    [InlineData("gracias @laura gómez!", "Laura Gómez", true)]
    [InlineData("@Laura Gómez", "Laura Gómez", true)]
    [InlineData("Hola @Ana", "Ana", true)]
    [InlineData("Hola @Anabel", "Ana", false)]          // es el inicio de otro nombre
    [InlineData("Hola @Anabel y @Ana.", "Ana", true)]   // la segunda sí es completa
    [InlineData("Laura Gómez sin arroba", "Laura Gómez", false)]
    [InlineData("", "Laura", false)]
    [InlineData("@", "", false)]
    public void HasMention_ExigeLaMencionCompleta(string text, string name, bool expected)
    {
        FeedText.HasMention(text, name).Should().Be(expected);
    }

    [Fact]
    public void Excerpt_CortaLosTextosLargos()
    {
        FeedText.Excerpt(new string('a', 200), 120).Should().HaveLength(121).And.EndWith("…");
        FeedText.Excerpt("  corto  ").Should().Be("corto");
    }
}
