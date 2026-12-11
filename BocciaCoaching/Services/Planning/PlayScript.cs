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
        public const int MaxJsonLength = 12000;

        public static readonly string[] Colors = { "blanca", "roja", "azul" };
        public static readonly string[] Kinds = { "rodando", "aerea", "banda", "golpea" };

        /// <summary>ES: Qué pasa en la jugada (lo que escribió el entrenador).</summary>
        public string? Description { get; set; }

        /// <summary>ES: Frase corta que se muestra debajo de la animación.</summary>
        public string? Caption { get; set; }

        public List<PlayBall> Balls { get; set; } = new();
        public List<PlayThrow> Throws { get; set; } = new();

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
            if (play.Balls.Count == 0 && play.Throws.Count == 0) return (null, null);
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

            var throws = new List<PlayThrow>();
            foreach (var t in Throws.Take(MaxThrows))
            {
                var color = Norm(t.Color);
                if (!Colors.Contains(color)) continue;
                var kind = Norm(t.Kind);
                if (!Kinds.Contains(kind)) kind = "rodando";
                var id = $"t{throws.Count + 1}";
                var hits = (t.Hits ?? new())
                    .Where(h => !string.IsNullOrWhiteSpace(h.BallId) && ids.Contains(h.BallId.Trim()))
                    .GroupBy(h => h.BallId.Trim(), StringComparer.OrdinalIgnoreCase)
                    .Select(g => g.First())
                    .Take(4)
                    .Select(h => new PlayHit { BallId = h.BallId.Trim(), ToX = X(h.ToX), ToY = Y(h.ToY) })
                    .ToList();
                throws.Add(new PlayThrow
                {
                    Id = id,
                    Color = color,
                    Box = Math.Clamp(t.Box, 1, 6),
                    Kind = kind,
                    ToX = X(t.ToX),
                    ToY = Y(t.ToY),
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
