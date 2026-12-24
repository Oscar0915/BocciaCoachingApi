using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BocciaCoaching.Infrastructure.Api;

/// <summary>
/// ES: Traduce los mensajes de la API (escritos en español) al inglés o al portugués con los catálogos
/// de <c>Resources/Messages</c>. Cada catálogo va del texto en español a su traducción; los textos con
/// valores usan {0}, {1}… en el lugar de cada valor. Si un mensaje no está en el catálogo, sale tal cual.
/// </summary>
public static class MessageLocalizer
{
    private sealed record Template(Regex Pattern, string Translation);

    private sealed class Catalog
    {
        public Dictionary<string, string> Exact { get; } = new(StringComparer.Ordinal);
        public List<Template> Templates { get; } = new();
    }

    private static readonly Lazy<Dictionary<string, Catalog>> Catalogs = new(Load);
    private static readonly Regex Placeholder = new(@"\{(\d+)\}", RegexOptions.Compiled);

    /// <summary>ES: Idiomas con catálogo (el español es el original).</summary>
    public static bool Supports(string? lang) => lang is "en" or "pt";

    public static string Translate(string? message, string? lang)
    {
        if (string.IsNullOrEmpty(message) || !Supports(lang) || !Catalogs.Value.TryGetValue(lang!, out var catalog))
            return message ?? string.Empty;
        var text = message.Trim();
        if (catalog.Exact.TryGetValue(text, out var exact)) return exact;
        foreach (var t in catalog.Templates)
        {
            var m = t.Pattern.Match(text);
            if (!m.Success) continue;
            return Placeholder.Replace(t.Translation, p =>
            {
                var g = m.Groups["p" + p.Groups[1].Value];
                return g.Success ? g.Value : p.Value;
            });
        }
        return message;
    }

    private static Dictionary<string, Catalog> Load()
    {
        var result = new Dictionary<string, Catalog>();
        var asm = Assembly.GetExecutingAssembly();
        foreach (var lang in new[] { "en", "pt" })
        {
            var name = asm.GetManifestResourceNames()
                .FirstOrDefault(n => n.EndsWith($"Messages.{lang}.json", StringComparison.OrdinalIgnoreCase));
            if (name == null) continue;
            using var stream = asm.GetManifestResourceStream(name)!;
            var map = JsonSerializer.Deserialize<Dictionary<string, string>>(stream) ?? new();
            var catalog = new Catalog();
            foreach (var (es, tr) in map)
            {
                if (!Placeholder.IsMatch(es))
                {
                    catalog.Exact[es.Trim()] = tr;
                    continue;
                }
                // "Se encontraron {0} atletas" → ^Se\ encontraron\ (?<p0>.+?)\ atletas$
                var pattern = "^" + string.Concat(Placeholder.Split(es).Select((part, i) =>
                    i % 2 == 0 ? Regex.Escape(part) : $"(?<p{part}>.+?)")) + "$";
                catalog.Templates.Add(new Template(new Regex(pattern, RegexOptions.Singleline | RegexOptions.CultureInvariant), tr));
            }
            // Primero las plantillas con más texto fijo: son las más específicas.
            catalog.Templates.Sort((a, b) =>
                Placeholder.Replace(b.Pattern.ToString(), "").Length.CompareTo(Placeholder.Replace(a.Pattern.ToString(), "").Length));
            result[lang] = catalog;
        }
        return result;
    }
}
