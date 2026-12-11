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

    [Fact]
    public void Keeps_elements_via_point_mount_and_success_zone()
    {
        const string json = """
            {
              "elements": [
                { "id": "zz", "type": "zona", "x": 9.3, "y": 2, "r": 9 },
                { "id": "c", "type": "Cono", "x": 4.6, "y": 3.9 },
                { "type": "obstaculo", "x": 6.2, "y": 1.2, "x2": 6.2, "y2": 2.6 },
                { "type": "nube", "x": 1, "y": 1 }
              ],
              "balls": [ { "id": "j", "color": "blanca", "x": 9.2, "y": 2 }, { "id": "a", "color": "azul", "x": 8.3, "y": 2.3 } ],
              "throws": [
                { "color": "roja", "box": 3, "kind": "golpea", "toX": 8.5, "toY": 2.3, "viaX": 5.4, "viaY": 3.4,
                  "successZoneId": "zz", "hits": [ { "ballId": "a", "toX": 9.7, "toY": 3.5 } ] },
                { "color": "roja", "box": 3, "kind": "montar", "toX": 9.7, "toY": 3.5, "onBallId": "a" }
              ]
            }
            """;
        var p = PlayScript.Parse(json)!;

        p.Elements.Select(e => e.Type).Should().Equal("zona", "cono", "obstaculo");
        p.Elements[0].R.Should().Be(2.5);
        p.Elements[2].Y2.Should().Be(2.6);
        p.Throws[0].Kind.Should().Be("desplaza");
        p.Throws[0].ViaX.Should().Be(5.4);
        p.Throws[0].SuccessZoneId.Should().Be("e1");
        p.Throws[1].OnBallId.Should().Be("a");
    }
}
