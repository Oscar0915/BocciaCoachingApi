using BocciaCoaching.Services.Planning;
using FluentAssertions;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>ES: Jugada animada del ejercicio: se guarda normalizada y dentro de la cancha.</summary>
public class PlayScriptTests
{
    [Fact]
    public void Normalizes_colors_kinds_boxes_and_court_limits()
    {
        const string json = """
            {
              "caption": "La roja entra aérea sobre la azul",
              "balls": [
                { "id": "j", "color": "Blanca", "x": 9, "y": 2.3 },
                { "id": "a1", "color": "AZUL", "x": 8, "y": 2.45 },
                { "id": "x", "color": "verde", "x": 5, "y": 1 }
              ],
              "throws": [
                { "color": "roja", "box": 9, "kind": "Aérea", "toX": 20, "toY": -1,
                  "hits": [ { "ballId": "a1", "toX": 8.5, "toY": 3 }, { "ballId": "nada", "toX": 1, "toY": 1 } ] },
                { "color": "azul", "box": 4, "kind": "volar", "toX": 9, "toY": 2.5,
                  "hits": [ { "ballId": "t1", "toX": 10, "toY": 2 } ] }
              ]
            }
            """;
        var p = PlayScript.Parse(json)!;

        p.Balls.Select(b => b.Color).Should().Equal("blanca", "azul");
        p.Throws[0].Box.Should().Be(6);
        p.Throws[0].Kind.Should().Be("aerea");
        p.Throws[0].ToX.Should().Be(12.5);
        p.Throws[0].ToY.Should().Be(0);
        p.Throws[0].Hits.Should().ContainSingle(h => h.BallId == "a1");
        p.Throws[1].Kind.Should().Be("rodando");
        p.Throws[1].Hits.Should().ContainSingle(h => h.BallId == "t1"); // bola lanzada antes
    }

    [Fact]
    public void Clean_rejects_bad_json_and_empties_blank_plays()
    {
        PlayScript.Clean("no es json").Error.Should().NotBeNull();
        PlayScript.Clean("""{ "balls": [], "throws": [] }""").Json.Should().BeNull();
        PlayScript.Clean(null).Should().Be(((string?)null, (string?)null));
        var (saved, error) = PlayScript.Clean("""{ "balls": [ { "id": "j", "color": "blanca", "x": 8, "y": 3 } ] }""");
        error.Should().BeNull();
        saved.Should().Contain("\"color\":\"blanca\"");
    }
}
