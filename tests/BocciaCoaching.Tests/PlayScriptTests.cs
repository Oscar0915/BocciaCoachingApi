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

    [Fact]
    public void Keeps_arrows_texts_forbidden_zones_caroms_and_balls_out()
    {
        const string json = """
            {
              "elements": [
                { "id": "ok", "type": "zona", "x": 9, "y": 2, "label": "Zona A" },
                { "id": "no", "type": "Prohibida", "x": 7, "y": 3, "r": 0.8 },
                { "type": "flecha", "x": 4, "y": 1, "x2": 6, "y2": 1.5 },
                { "type": "texto", "x": 6, "y": 5, "label": "  Abrir por aquí  " },
                { "type": "texto", "x": 6, "y": 5 }
              ],
              "balls": [
                { "id": "j", "color": "blanca", "x": 9, "y": 2 },
                { "id": "a1", "color": "azul", "x": 8.4, "y": 2.2 },
                { "id": "a2", "color": "azul", "x": 9.6, "y": 2.4 }
              ],
              "throws": [
                { "color": "roja", "box": 3, "kind": "desplaza", "toX": 8.4, "toY": 2.2,
                  "successZoneId": "ok", "failZoneId": "no",
                  "hits": [
                    { "ballId": "a1", "toX": 9.5, "toY": 2.3, "by": "a2" },
                    { "ballId": "a2", "toX": 12.5, "toY": 2.5, "by": "a1", "out": true }
                  ] },
                { "color": "roja", "box": 3, "kind": "Bloquea", "toX": 6, "toY": 2.5, "failZoneId": "ok" }
              ]
            }
            """;
        var p = PlayScript.Parse(json)!;

        p.Elements.Select(e => e.Type).Should().Equal("zona", "prohibida", "flecha", "texto");
        p.Elements[0].Label.Should().Be("Zona A");
        p.Elements[1].R.Should().Be(0.8);
        p.Elements[2].X2.Should().Be(6);
        p.Elements[3].Label.Should().Be("Abrir por aquí");
        p.Throws[0].SuccessZoneId.Should().Be("e1");
        p.Throws[0].FailZoneId.Should().Be("e2");
        p.Throws[0].Hits[0].By.Should().BeNull(); // a2 todavía no fue golpeada
        p.Throws[0].Hits[1].By.Should().Be("a1"); // carambola
        p.Throws[0].Hits[1].Out.Should().BeTrue();
        p.Throws[1].Kind.Should().Be("bloquea");
        p.Throws[1].FailZoneId.Should().BeNull(); // "ok" no es una zona prohibida
        p.ToJson().Should().NotContain("\"out\":false");
    }

    [Fact]
    public void Keeps_aerial_bounce_force_thrown_ball_out_and_new_elements()
    {
        const string json = """
            {
              "balls": [ { "id": "j", "color": "blanca", "x": 9, "y": 3 }, { "id": "a1", "color": "azul", "x": 8.6, "y": 3 } ],
              "elements": [
                { "id": "m", "type": "medida", "x": 9, "y": 3, "x2": 9.5, "y2": 3 },
                { "id": "l", "type": "Línea", "x": 7.5, "y": 0, "x2": 7.5, "y2": 6, "label": "límite" }
              ],
              "throws": [
                { "color": "roja", "box": 3, "kind": "aerea", "landX": 8.2, "landY": 2.9, "toX": 9.1, "toY": 3,
                  "force": "Fuerte", "hits": [ { "ballId": "a1", "toX": 10, "toY": 3.4 } ] },
                { "color": "roja", "box": 3, "kind": "rodando", "landX": 6, "landY": 3, "toX": 12.5, "toY": 4,
                  "force": "media", "out": true },
                { "color": "azul", "box": 4, "kind": "desplaza", "toX": 9, "toY": 3,
                  "hits": [ { "ballId": "t2", "toX": 10, "toY": 3 } ] }
              ]
            }
            """;
        var p = PlayScript.Parse(json)!;

        p.Elements.Select(e => e.Type).Should().Equal("medida", "linea");
        p.Elements[0].X2.Should().Be(9.5);
        p.Elements[1].Y2.Should().Be(6);
        p.Elements[1].Label.Should().Be("límite");

        p.Throws[0].LandX.Should().Be(8.2);
        p.Throws[0].LandY.Should().Be(2.9);
        p.Throws[0].Force.Should().Be("fuerte");
        p.Throws[0].Hits.Should().ContainSingle(h => h.BallId == "a1");

        // El pique solo aplica a la aérea; "media" es el valor por defecto y no se guarda.
        p.Throws[1].LandX.Should().BeNull();
        p.Throws[1].Force.Should().BeNull();
        p.Throws[1].Out.Should().BeTrue();

        // La bola que salió de la cancha ya no se puede golpear.
        p.Throws[2].Hits.Should().BeEmpty();

        PlayScript.Parse(p.ToJson())!.ToJson().Should().Be(p.ToJson());
    }
}
