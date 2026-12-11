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
        public const int MaxElements = 20;
        public const int MaxJsonLength = 12000;

        public static readonly string[] Colors = { "blanca", "roja", "azul" };
        /// <summary>
        /// ES: rodando | aerea | banda | desplaza (choca y mueve otras bolas) | montar (queda encima de
        /// otra) | empuja (empuja la blanca). "golpea" (versión anterior) se lee como desplaza.
        /// </summary>
        public static readonly string[] Kinds = { "rodando", "aerea", "banda", "desplaza", "montar", "empuja" };
        public static readonly string[] ElementTypes = { "cono", "obstaculo", "zona" };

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
            foreach (var e in (Elements ?? new()).Take(MaxElements))
            {
                var type = Norm(e.Type);
                if (!ElementTypes.Contains(type)) continue;
                var id = $"e{elements.Count + 1}";
                elements.Add(new PlayElement
                {
                    Id = id,
                    Type = type,
                    X = X(e.X),
                    Y = Y(e.Y),
                    X2 = type == "obstaculo" ? X(e.X2 ?? e.X) : null,
                    Y2 = type == "obstaculo" ? Y(e.Y2 ?? e.Y + 1) : null,
                    R = type == "zona" ? Math.Round(Math.Clamp(e.R ?? 0.6, 0.2, 2.5), 2) : null,
                });
                if (type == "zona") zones.Add(id);
            }
            // Las referencias a zonas usan el id viejo: se traduce por posición.
            var zoneRename = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var oldElements = (Elements ?? new()).Take(MaxElements).Where(e => ElementTypes.Contains(Norm(e.Type))).ToList();
            for (var i = 0; i < oldElements.Count; i++)
                if (!string.IsNullOrWhiteSpace(oldElements[i].Id)) zoneRename[oldElements[i].Id.Trim()] = elements[i].Id;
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
                var hits = (t.Hits ?? new())
                    .Where(h => !string.IsNullOrWhiteSpace(h.BallId) && ids.Contains(h.BallId.Trim()))
                    .GroupBy(h => h.BallId.Trim(), StringComparer.OrdinalIgnoreCase)
                    .Select(g => g.First())
                    .Take(4)
                    .Select(h => new PlayHit { BallId = h.BallId.Trim(), ToX = X(h.ToX), ToY = Y(h.ToY) })
                    .ToList();
                var onBall = kind == "montar" && !string.IsNullOrWhiteSpace(t.OnBallId) && ids.Contains(t.OnBallId.Trim())
                    ? t.OnBallId.Trim()
                    : null;
                var zone = !string.IsNullOrWhiteSpace(t.SuccessZoneId) && zoneRename.TryGetValue(t.SuccessZoneId.Trim(), out var z) && zones.Contains(z)
                    ? z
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
                    OnBallId = onBall,
                    SuccessZoneId = zone,
                    Hits = hits,
                    Note = Trim(t.Note, 160),
                });
                ids.Add(id);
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

    /// <summary>ES: Elemento de la cancha: cono, obstáculo (barra de (X,Y) a (X2,Y2)) o zona objetivo (radio R).</summary>
    public sealed class PlayElement
    {
        public string Id { get; set; } = string.Empty;
        /// <summary>ES: cono | obstaculo | zona.</summary>
        public string Type { get; set; } = "cono";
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
        /// <summary>ES: rodando | aerea | banda | golpea.</summary>
        public string Kind { get; set; } = "rodando";
        /// <summary>ES: Dónde queda la bola lanzada.</summary>
        public double ToX { get; set; }
        public double ToY { get; set; }
        /// <summary>ES: Punto de paso (la bola rodea por ahí).</summary>
        public double? ViaX { get; set; }
        public double? ViaY { get; set; }

        /// <summary>ES: Montar: bola sobre la que queda.</summary>
        public string? OnBallId { get; set; }

        /// <summary>ES: Éxito si la bola lanzada queda dentro de esta zona objetivo.</summary>
        public string? SuccessZoneId { get; set; }

        /// <summary>ES: Bolas que golpea y dónde terminan.</summary>
        public List<PlayHit> Hits { get; set; } = new();
        public string? Note { get; set; }
    }

    public sealed class PlayHit
    {
        public string BallId { get; set; } = string.Empty;
        public double ToX { get; set; }
        public double ToY { get; set; }
    }
}
