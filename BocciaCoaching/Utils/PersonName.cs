using System.Globalization;
using System.Text;

namespace BocciaCoaching.Utils
{
    /// <summary>
    /// ES: Separa un nombre completo en nombres y apellidos cuando llega en un solo texto
    /// (registro con Google o versiones anteriores de la app).
    /// «Ana González» → Ana | González; «Juan Pérez Gómez» → Juan | Pérez Gómez;
    /// «María José Pérez» → María José | Pérez; «Juan Carlos Pérez Gómez» → Juan Carlos | Pérez Gómez;
    /// «Juan de la Cruz Pérez» → Juan | de la Cruz Pérez. Las partículas (de, del, la…) van con la palabra siguiente.
    /// </summary>
    public static class PersonName
    {
        private static readonly HashSet<string> Particles = new()
        {
            "de", "del", "la", "las", "los", "da", "das", "do", "dos", "van", "von", "y", "e", "di", "le",
        };

        /// <summary>ES: Nombres de pila frecuentes como segundo nombre (para «María José Pérez»).</summary>
        private static readonly HashSet<string> GivenNames = new()
        {
            "maria", "jose", "juan", "ana", "luis", "carlos", "andres", "felipe", "david", "daniel", "alejandro",
            "alejandra", "camila", "valentina", "sofia", "isabel", "isabella", "fernanda", "paula", "andrea",
            "carolina", "catalina", "lucia", "elena", "eduardo", "antonio", "manuel", "miguel", "angel", "pablo",
            "pedro", "jesus", "alberto", "enrique", "fernando", "francisco", "javier", "jorge", "ricardo",
            "sebastian", "santiago", "nicolas", "mateo", "esteban", "julian", "cristian", "alexander", "alexandra",
            "patricia", "marcela", "viviana", "liliana", "cecilia", "teresa", "rosa", "carmen", "beatriz",
            "eugenia", "cristina", "esperanza", "milena", "lorena", "adriana", "natalia", "juliana", "gabriela",
            "daniela", "mariana", "victoria", "emilia", "ines", "mercedes", "fernando", "armando", "augusto",
            "camilo", "diego", "emilio", "gabriel", "gustavo", "hernan", "ignacio", "ivan", "joaquin", "leonardo",
            "marcos", "mario", "martin", "mauricio", "oscar", "rafael", "ramon", "raul", "rodrigo", "samuel",
            "sergio", "simon", "tomas", "vicente", "fabian", "ernesto", "elias", "dario", "cesar", "arturo",
            "jhon", "john", "joao", "luiza", "luisa", "helena", "estefania", "sara", "laura", "monica", "gloria",
            "pilar", "consuelo", "amparo", "socorro", "piedad", "lucero", "yolanda", "sandra", "claudia",
            "angela", "angelica", "veronica", "johana", "johanna", "yesenia", "tatiana", "katherine", "marta",
            "martha", "luz", "stella", "estela", "inés", "fe", "paz", "sol", "del", "jesús",
        };

        public static (string First, string Last) Split(string? full)
        {
            var words = (full ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (words.Length == 0) return ("", "");
            // Unidades: cada palabra, con las partículas pegadas a la que sigue.
            var units = new List<string>();
            var pending = new List<string>();
            foreach (var w in words)
            {
                pending.Add(w);
                if (Particles.Contains(Key(w))) continue;
                units.Add(string.Join(' ', pending));
                pending.Clear();
            }
            if (pending.Count > 0)
            {
                if (units.Count == 0) units.Add(string.Join(' ', pending));
                else units[^1] = $"{units[^1]} {string.Join(' ', pending)}";
            }

            int firstCount = units.Count switch
            {
                1 => 1,
                2 => 1,
                3 => GivenNames.Contains(LastWordKey(units[1])) ? 2 : 1,
                _ => 2,
            };
            return (string.Join(' ', units.Take(firstCount)), string.Join(' ', units.Skip(firstCount)));
        }

        private static string LastWordKey(string unit) => Key(unit.Split(' ')[^1]);

        private static string Key(string word)
        {
            var d = word.ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (var ch in d)
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(ch);
            return sb.ToString();
        }
    }
}
