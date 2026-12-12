using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using BocciaCoaching.Models.DTO.General;

namespace BocciaCoaching.Services.Planning
{
    public sealed class PlayDraftRequestDto
    {
        /// <summary>ES: Cómo se comportan las bochas, en palabras del entrenador.</summary>
        public string Description { get; set; } = string.Empty;
        public string? ComponentKey { get; set; }
        public string? Code { get; set; }
        public string? Name { get; set; }
        /// <summary>ES: Color del atleta (roja | azul) y su cajón, si el montaje ya los tiene.</summary>
        public string? BallColor { get; set; }
        public int? Box { get; set; }
    }

    public sealed class PlayDraftDto
    {
        /// <summary>ES: Jugada lista para el editor (JSON de PlayScript).</summary>
        public string PlayJson { get; set; } = string.Empty;
    }

    public interface IPlayDraftService
    {
        Task<ResponseContract<PlayDraftDto>> DraftAsync(PlayDraftRequestDto dto, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Convierte la descripción del entrenador en un borrador de jugada con un modelo de IA
    /// (API de Anthropic). La clave va en la variable de entorno ANTHROPIC_API_KEY (o
    /// Anthropic:ApiKey); sin clave responde que la IA no está configurada. El borrador se
    /// normaliza (PlayScript) y el entrenador lo corrige en la cancha.
    /// </summary>
    public sealed class PlayDraftService(
        HttpClient http,
        IConfiguration configuration,
        ILogger<PlayDraftService> logger) : IPlayDraftService
    {
        private const string DefaultModel = "claude-sonnet-5-5";

        private string? ApiKey => configuration["Anthropic:ApiKey"] is { Length: > 0 } k ? k : configuration["ANTHROPIC_API_KEY"];
        private string Model => configuration["Anthropic:Model"] is { Length: > 0 } m ? m : DefaultModel;

        private const string SystemPrompt = """
            Eres un entrenador experto de boccia (reglamento BISFed). Conviertes la descripción de un ejercicio
            en una jugada para animarla en una cancha vista desde arriba. Responde SOLO usando la herramienta "jugada".

            Cancha acostada, medidas en metros:
            - x a lo largo: 0 a 2,5 es la zona de cajones; 2,5 es la línea de lanzamiento; 12,5 es el fondo.
            - y a lo ancho: 0 a 6. El cajón i ocupa y = i-1 a i (cajón 1 arriba, cajón 6 abajo). La bola sale del
              frente del cajón: (2,5 ; i-0,5).
            - Línea en V: vértice en (4 ; 3), brazos que llegan a las bandas en x = 5,5. La blanca debe quedar más
              allá de la V (x > 5,5 en el centro). Cruz central en (7,5 ; 3).
            - "a N metros" significa N metros desde la línea de lanzamiento (x = 2,5 + N) salvo que diga diagonal.
            - Individual: la roja lanza desde el cajón 3 y la azul desde el cajón 4.
            - Una bola mide 8,6 cm: "pegada" o "junto a" es a 0,1-0,2 m; "delante" es más cerca de los cajones
              (x menor); "detrás" es más al fondo (x mayor).

            Jugada:
            - balls: bolas que ya están en la cancha al empezar (blanca, rojas, azules) con id corto (j, a1, r1…).
            - elements: con id corto (e1, e2…) y label opcional (nombre corto que se muestra):
              conos (type "cono", x, y), obstáculos (type "obstaculo", barra de x,y a x2,y2), zonas objetivo
              (type "zona", centro x,y y radio r en metros), zonas prohibidas donde la bola no debe quedar
              (type "prohibida", centro y radio), flechas de indicación (type "flecha", de x,y a x2,y2),
              textos sobre la cancha (type "texto", x, y y label), medidas que muestran la distancia entre dos
              puntos (type "medida", de x,y a x2,y2) y líneas marcadas en el piso (type "linea", de x,y a x2,y2,
              con label opcional, p. ej. "límite").
            - throws: lanzamientos en orden. color, box (1-6), kind: rodando | aerea (pasa por encima) |
              banda (rebota en la banda) | desplaza (choca y mueve otras bolas) | montar (queda encima de
              onBallId) | empuja (empuja la blanca) | bloquea (queda delante tapando el paso), toX/toY (dónde
              queda la lanzada), viaX/viaY opcional (punto de paso para rodear un obstáculo), landX/landY
              opcional solo en aerea (dónde pica la bola: cae ahí y sigue rodando hasta toX/toY; si en ese tramo
              golpea bolas, van en hits), force opcional (suave | media | fuerte), out: true si la bola lanzada
              sale de la cancha (toX/toY en el borde por donde sale), hits: bolas que
              golpea (ballId de balls o "t1", "t2"… de lanzamientos anteriores) y dónde terminan; en una
              carambola la bola golpeada por otra bola desplazada lleva "by" con el ballId de esa bola; "out":
              true si la bola sale de la cancha (termina en el borde). successZoneId si vale cuando la bola
              lanzada queda en esa zona y failZoneId si no vale cuando queda en esa zona prohibida.
            - caption: una frase corta en español que explica la jugada (máx. 120 caracteres).
            Si la descripción no menciona la blanca pero el ejercicio la necesita, ponla en un lugar razonable.
            """;

        private static readonly JsonObject Schema = JsonNode.Parse("""
            {
              "type": "object",
              "properties": {
                "caption": { "type": "string" },
                "elements": {
                  "type": "array",
                  "items": {
                    "type": "object",
                    "properties": {
                      "id": { "type": "string" },
                      "type": { "type": "string", "enum": ["cono", "obstaculo", "zona", "prohibida", "flecha", "texto", "medida", "linea"] },
                      "label": { "type": "string" },
                      "x": { "type": "number" },
                      "y": { "type": "number" },
                      "x2": { "type": "number" },
                      "y2": { "type": "number" },
                      "r": { "type": "number" }
                    },
                    "required": ["id", "type", "x", "y"]
                  }
                },
                "balls": {
                  "type": "array",
                  "items": {
                    "type": "object",
                    "properties": {
                      "id": { "type": "string" },
                      "color": { "type": "string", "enum": ["blanca", "roja", "azul"] },
                      "x": { "type": "number" },
                      "y": { "type": "number" }
                    },
                    "required": ["id", "color", "x", "y"]
                  }
                },
                "throws": {
                  "type": "array",
                  "items": {
                    "type": "object",
                    "properties": {
                      "color": { "type": "string", "enum": ["blanca", "roja", "azul"] },
                      "box": { "type": "integer" },
                      "kind": { "type": "string", "enum": ["rodando", "aerea", "banda", "desplaza", "montar", "empuja", "bloquea"] },
                      "viaX": { "type": "number" },
                      "viaY": { "type": "number" },
                      "landX": { "type": "number" },
                      "landY": { "type": "number" },
                      "force": { "type": "string", "enum": ["suave", "media", "fuerte"] },
                      "out": { "type": "boolean" },
                      "onBallId": { "type": "string" },
                      "successZoneId": { "type": "string" },
                      "failZoneId": { "type": "string" },
                      "toX": { "type": "number" },
                      "toY": { "type": "number" },
                      "hits": {
                        "type": "array",
                        "items": {
                          "type": "object",
                          "properties": {
                            "ballId": { "type": "string" },
                            "toX": { "type": "number" },
                            "toY": { "type": "number" },
                            "by": { "type": "string" },
                            "out": { "type": "boolean" }
                          },
                          "required": ["ballId", "toX", "toY"]
                        }
                      },
                      "note": { "type": "string" }
                    },
                    "required": ["color", "box", "kind", "toX", "toY"]
                  }
                }
              },
              "required": ["caption", "balls", "throws"]
            }
            """)!.AsObject();

        public async Task<ResponseContract<PlayDraftDto>> DraftAsync(PlayDraftRequestDto dto, CancellationToken ct = default)
        {
            var description = (dto.Description ?? "").Trim();
            if (description.Length < 15)
                return ResponseContract<PlayDraftDto>.Invalid("Describe la jugada con un poco más de detalle.");
            if (description.Length > 2000)
                return ResponseContract<PlayDraftDto>.Invalid("La descripción no puede superar 2000 caracteres.");
            if (string.IsNullOrWhiteSpace(ApiKey))
                return ResponseContract<PlayDraftDto>.Invalid(
                    "La IA no está configurada en el servidor (falta ANTHROPIC_API_KEY). Arma la jugada en la cancha.");

            var context = $"""
                Ejercicio: {dto.Code} {dto.Name} (componente: {dto.ComponentKey}).
                Color del atleta: {dto.BallColor ?? "roja"}. Cajón del atleta: {dto.Box?.ToString() ?? "según el color"}.

                Descripción del entrenador:
                {description}
                """;

            var body = new JsonObject
            {
                ["model"] = Model,
                ["max_tokens"] = 2000,
                ["system"] = SystemPrompt,
                ["tools"] = new JsonArray(new JsonObject
                {
                    ["name"] = "jugada",
                    ["description"] = "Jugada del ejercicio para animarla en la cancha.",
                    ["input_schema"] = Schema.DeepClone(),
                }),
                ["tool_choice"] = new JsonObject { ["type"] = "tool", ["name"] = "jugada" },
                ["messages"] = new JsonArray(new JsonObject { ["role"] = "user", ["content"] = context }),
            };

            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.anthropic.com/v1/messages")
                {
                    Content = JsonContent.Create(body),
                };
                request.Headers.Add("x-api-key", ApiKey);
                request.Headers.Add("anthropic-version", "2023-06-01");
                using var response = await http.SendAsync(request, ct);
                var text = await response.Content.ReadAsStringAsync(ct);
                if (!response.IsSuccessStatusCode)
                {
                    logger.LogWarning("Borrador de jugada: la IA respondió {Status}: {Body}", (int)response.StatusCode,
                        text.Length > 500 ? text[..500] : text);
                    return ResponseContract<PlayDraftDto>.Fail("La IA no pudo armar la jugada ahora. Intenta de nuevo o ármala en la cancha.");
                }

                var input = JsonNode.Parse(text)?["content"]?.AsArray()
                    .FirstOrDefault(c => c?["type"]?.GetValue<string>() == "tool_use")?["input"];
                var play = input is null ? null : PlayScript.Parse(input.ToJsonString());
                if (play is null || (play.Balls.Count == 0 && play.Throws.Count == 0 && play.Elements.Count == 0))
                    return ResponseContract<PlayDraftDto>.Fail("La IA no entendió la jugada. Agrega más detalle o ármala en la cancha.");
                play.Description = description;
                return ResponseContract<PlayDraftDto>.Ok(new PlayDraftDto { PlayJson = play.ToJson() }, "Borrador de la jugada");
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
            {
                logger.LogWarning(e, "Borrador de jugada: no se pudo consultar la IA");
                return ResponseContract<PlayDraftDto>.Fail("No se pudo conectar con la IA. Intenta de nuevo o arma la jugada en la cancha.");
            }
        }
    }
}
