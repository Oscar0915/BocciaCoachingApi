using System.Text.Json;
using System.Text.Json.Serialization;

namespace BocciaCoaching.Services.Planning
{
    /// <summary>
    /// ES: Jugada de un ejercicio: bolas que ya están en la cancha y lanzamientos en orden (de qué
    /// cajón, cómo entra la bola, dónde queda y qué bolas golpea). La app la anima igual para el
    /// entrenador y el atleta.
    ///
    /// Coordenadas en metros de la cancha acostada: x a lo largo (2,5 = línea de lanzamiento,
    /// 12,5 = fondo) e y a lo ancho (0..6; el cajón i ocupa y = i-1..i).
    /// </summary>
    public sealed class PlayScript
    {
        public const int MaxBalls = 13;
        public const int MaxThrows = 12;
        public const int MaxElements = 24;
        public const int MaxHits = 6;
        public const int MaxJsonLength = 12000;

        public static readonly string[] Colors = { "blanca", "roja", "azul" };
        /// <summary>
        /// ES: rodando | aerea | banda | desplaza (choca y mueve otras bolas) | montar (queda encima de
        /// otra) | empuja (empuja la blanca) | bloquea (queda delante tapando el paso). "golpea"
        /// (versión anterior) se lee como desplaza.
        /// </summary>
        public static readonly string[] Kinds = { "rodando", "aerea", "banda", "desplaza", "montar", "empuja", "bloquea" };

        /// <summary>
        /// ES: cono | obstaculo (barra) | zona (objetivo) | prohibida (zona donde no vale) | flecha
        /// (indicación de X,Y a X2,Y2) | texto (etiqueta en X,Y) | medida (regla de X,Y a X2,Y2 que
        /// muestra la distancia) | linea (cinta en el piso de X,Y a X2,Y2, con nombre opcional).
        /// </summary>
        public static readonly string[] ElementTypes = { "cono", "obstaculo", "zona", "prohibida", "flecha", "texto", "medida", "linea" };

        /// <summary>ES: Fuerza del lanzamiento (cambia la velocidad de la animación). Null = media.</summary>
        public static readonly string[] Forces = { "suave", "media", "fuerte" };

        /// <summary>ES: Elementos con dos puntas (X,Y)–(X2,Y2).</summary>
        private static bool HasEnd(string type) => type is "obstaculo" or "flecha" or "medida" or "linea";

        /// <summary>ES: Elementos con radio.</summary>
        private static bool IsArea(string type) => type is "zona" or "prohibida";

        /// <summary>ES: Qué pasa en la jugada (lo que escribió el entrenador).</summary>
        public string? Description { get; set; }

        /// <summary>ES: Frase corta que se muestra debajo de la animación.</summary>
        public string? Caption { get; set; }

        public List<PlayBall> Balls { get; set; } = new();
        public List<PlayThrow> Throws { get; set; } = new();

        /// <summary>ES: Conos, obstáculos y zonas objetivo de la cancha.</summary>
        public List<PlayElement> Elements { get; set; } = new();

        private static readonly JsonSerializerOptions Json = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            PropertyNameCaseInsensitive = true,
        };

        public string ToJson() => JsonSerializer.Serialize(this, Json);

        /// <summary>ES: Lee y normaliza una jugada. Null si el texto no es una jugada válida.</summary>
        public static PlayScript? Parse(string? json)
        {
            if (string.IsNullOrWhiteSpace(json) || json.Length > MaxJsonLength) return null;
            try
            {
                var play = JsonSerializer.Deserialize<PlayScript>(json, Json);
                return play?.Normalize();
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>ES: Normaliza y devuelve el JSON guardable, o un error.</summary>
        public static (string? Json, string? Error) Clean(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return (null, null);
            if (json.Length > MaxJsonLength) return (null, "La jugada es demasiado larga.");
            var play = Parse(json);
            if (play is null) return (null, "La jugada no tiene un formato válido.");
            if (play.Balls.Count == 0 && play.Throws.Count == 0 && play.Elements.Count == 0) return (null, null);
            return (play.ToJson(), null);
        }

        private static double X(double v) => Math.Round(Math.Clamp(v, 2.5, 12.5), 2);
        private static double Y(double v) => Math.Round(Math.Clamp(v, 0.0, 6.0), 2);

        private static string Norm(string? v) => (v ?? "").Trim().ToLowerInvariant()
            .Replace("á", "a").Replace("é", "e").Replace("í", "i").Replace("ó", "o").Replace("ú", "u");

        /// <summary>
        /// ES: Deja la jugada dentro de la cancha y con valores conocidos: colores, cajones 1-6,
        /// tipos de lanzamiento, máximo 13 bolas iniciales y 12 lanzamientos, ids únicos.
        /// </summary>
        public PlayScript Normalize()
        {
            Description = Trim(Description, 2000);
            Caption = Trim(Caption, 200);

            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var balls = new List<PlayBall>();
            foreach (var b in Balls.Take(MaxBalls))
            {
                var color = Norm(b.Color);
                if (!Colors.Contains(color)) continue;
                var id = string.IsNullOrWhiteSpace(b.Id) ? $"b{balls.Count + 1}" : b.Id.Trim();
                if (id.Length > 12 || !ids.Add(id)) id = $"b{balls.Count + 1}";
                ids.Add(id);
                balls.Add(new PlayBall { Id = id, Color = color, X = X(b.X), Y = Y(b.Y) });
            }
            Balls = balls;

            var elements = new List<PlayElement>();
            var zones = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var forbidden = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // Las referencias a zonas usan el id viejo: se traduce al nuevo (e1, e2…).
            var zoneRename = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in (Elements ?? new()).Take(MaxElements))
            {
                var type = Norm(e.Type);
                if (!ElementTypes.Contains(type)) continue;
                var label = Trim(e.Label, 40);
                // Un texto sin nada escrito no se muestra.
                if (type == "texto" && label is null) continue;
                var id = $"e{elements.Count + 1}";
                elements.Add(new PlayElement
                {
                    Id = id,
                    Type = type,
                    X = X(e.X),
                    Y = Y(e.Y),
                    X2 = HasEnd(type) ? X(e.X2 ?? e.X + (type == "flecha" ? 1 : 0)) : null,
                    Y2 = HasEnd(type) ? Y(e.Y2 ?? e.Y + (type == "flecha" ? 0 : 1)) : null,
                    R = IsArea(type) ? Math.Round(Math.Clamp(e.R ?? 0.6, 0.2, 2.5), 2) : null,
                    Label = label,
                });
                if (type == "zona") zones.Add(id);
                if (type == "prohibida") forbidden.Add(id);
                if (!string.IsNullOrWhiteSpace(e.Id)) zoneRename[e.Id.Trim()] = id;
            }
            Elements = elements;

            var throws = new List<PlayThrow>();
            foreach (var t in Throws.Take(MaxThrows))
            {
                var color = Norm(t.Color);
                if (!Colors.Contains(color)) continue;
                var kind = Norm(t.Kind);
                if (kind == "golpea") kind = "desplaza";
                if (!Kinds.Contains(kind)) kind = "rodando";
                var id = $"t{throws.Count + 1}";
                var hits = new List<PlayHit>();
                foreach (var h in (t.Hits ?? new()).Where(h => !string.IsNullOrWhiteSpace(h.BallId)))
                {
                    var ballId = h.BallId.Trim();
                    if (!ids.Contains(ballId) || hits.Any(x => x.BallId.Equals(ballId, StringComparison.OrdinalIgnoreCase))) continue;
                    if (hits.Count >= MaxHits) break;
                    // Carambola: la golpea otra bola desplazada antes en este mismo lanzamiento.
                    var by = string.IsNullOrWhiteSpace(h.By) ? null : h.By.Trim();
                    if (by != null && !hits.Any(x => x.BallId.Equals(by, StringComparison.OrdinalIgnoreCase))) by = null;
                    hits.Add(new PlayHit
                    {
                        BallId = ballId,
                        ToX = X(h.ToX),
                        ToY = Y(h.ToY),
                        By = by,
                        Out = h.Out == true ? true : null,
                    });
                }
                var onBall = kind == "montar" && !string.IsNullOrWhiteSpace(t.OnBallId) && ids.Contains(t.OnBallId.Trim())
                    ? t.OnBallId.Trim()
                    : null;
                var zone = !string.IsNullOrWhiteSpace(t.SuccessZoneId) && zoneRename.TryGetValue(t.SuccessZoneId.Trim(), out var z) && zones.Contains(z)
                    ? z
                    : null;
                // Aérea con pique: cae en (LandX, LandY) y sigue rodando hasta (ToX, ToY).
                var land = kind == "aerea" && t.LandX is { } lx && t.LandY is { } ly ? (X: X(lx), Y: Y(ly)) : ((double X, double Y)?)null;
                var force = Norm(t.Force);
                var fail = !string.IsNullOrWhiteSpace(t.FailZoneId) && zoneRename.TryGetValue(t.FailZoneId.Trim(), out var f) && forbidden.Contains(f)
                    ? f
                    : null;
                throws.Add(new PlayThrow
                {
                    Id = id,
                    Color = color,
                    Box = Math.Clamp(t.Box, 1, 6),
                    Kind = kind,
                    ToX = X(t.ToX),
                    ToY = Y(t.ToY),
                    ViaX = t.ViaX is { } vx && t.ViaY is not null ? X(vx) : null,
                    ViaY = t.ViaY is { } vy && t.ViaX is not null ? Y(vy) : null,
                    LandX = land?.X,
                    LandY = land?.Y,
                    Force = Forces.Contains(force) && force != "media" ? force : null,
                    Out = t.Out == true ? true : null,
                    OnBallId = onBall,
                    SuccessZoneId = zone,
                    FailZoneId = fail,
                    Hits = hits,
                    Note = Trim(t.Note, 160),
                });
                // Una bola lanzada que sale de la cancha ya no la puede golpear otro lanzamiento.
                if (t.Out != true) ids.Add(id);
            }
            Throws = throws;
            return this;
        }

        private static string? Trim(string? v, int max)
        {
            if (string.IsNullOrWhiteSpace(v)) return null;
            var s = v.Trim();
            return s.Length > max ? s[..max] : s;
        }
    }

    /// <summary>
    /// ES: Elemento de la cancha: cono, obstáculo (barra de (X,Y) a (X2,Y2)), zona objetivo o
    /// prohibida (radio R), flecha de indicación (de (X,Y) a (X2,Y2)) o texto.
    /// </summary>
    public sealed class PlayElement
    {
        public string Id { get; set; } = string.Empty;
        /// <summary>ES: cono | obstaculo | zona | prohibida | flecha | texto.</summary>
        public string Type { get; set; } = "cono";
        /// <summary>ES: Nombre o texto que se muestra (obligatorio en "texto").</summary>
        public string? Label { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public double? X2 { get; set; }
        public double? Y2 { get; set; }
        public double? R { get; set; }
    }

    /// <summary>ES: Bola que ya está en la cancha al empezar.</summary>
    public sealed class PlayBall
    {
        public string Id { get; set; } = string.Empty;
        /// <summary>ES: blanca | roja | azul.</summary>
        public string Color { get; set; } = "blanca";
        public double X { get; set; }
        public double Y { get; set; }
    }

    /// <summary>ES: Un lanzamiento de la jugada.</summary>
    public sealed class PlayThrow
    {
        /// <summary>ES: t1, t2…: las bolas lanzadas también pueden ser golpeadas después.</summary>
        public string Id { get; set; } = string.Empty;
        /// <summary>ES: Bola que se lanza: roja | azul | blanca.</summary>
        public string Color { get; set; } = "roja";
        /// <summary>ES: Cajón desde el que se lanza (1-6).</summary>
        public int Box { get; set; } = 3;
        /// <summary>ES: rodando | aerea | banda | desplaza | montar | empuja | bloquea.</summary>
        public string Kind { get; set; } = "rodando";
        /// <summary>ES: Dónde queda la bola lanzada.</summary>
        public double ToX { get; set; }
        public double ToY { get; set; }
        /// <summary>ES: Punto de paso (la bola rodea por ahí).</summary>
        public double? ViaX { get; set; }
        public double? ViaY { get; set; }

        /// <summary>ES: Aérea con pique: dónde cae la bola antes de seguir rodando hasta (ToX, ToY).</summary>
        public double? LandX { get; set; }
        public double? LandY { get; set; }

        /// <summary>ES: suave | fuerte (null = media). Solo cambia la velocidad de la animación.</summary>
        public string? Force { get; set; }

        /// <summary>ES: La bola lanzada sale de la cancha (termina en el borde y se retira).</summary>
        public bool? Out { get; set; }

        /// <summary>ES: Montar: bola sobre la que queda.</summary>
        public string? OnBallId { get; set; }

        /// <summary>ES: Éxito si la bola lanzada queda dentro de esta zona objetivo.</summary>
        public string? SuccessZoneId { get; set; }

        /// <summary>ES: No vale si la bola lanzada queda dentro de esta zona prohibida.</summary>
        public string? FailZoneId { get; set; }

        /// <summary>ES: Bolas que golpea y dónde terminan.</summary>
        public List<PlayHit> Hits { get; set; } = new();
        public string? Note { get; set; }
    }

    /// <summary>ES: Bola desplazada en un lanzamiento y dónde termina.</summary>
    public sealed class PlayHit
    {
        public string BallId { get; set; } = string.Empty;
        public double ToX { get; set; }
        public double ToY { get; set; }

        /// <summary>
        /// ES: Carambola: id de la bola desplazada (en este lanzamiento) que la golpea. Null = la
        /// golpea la bola lanzada.
        /// </summary>
        public string? By { get; set; }

        /// <summary>ES: La bola sale de la cancha (termina en el borde y se retira).</summary>
        public bool? Out { get; set; }
    }
}
