namespace BocciaCoaching.Services.I18n
{
    /// <summary>
    /// ES: Textos que el servidor genera para el usuario (notificaciones y push) en el idioma
    /// de cada receptor: español (es, por defecto), inglés (en) o portugués (pt). El idioma
    /// vive en User.Language y lo manda la app (ajustes o registro del push).
    /// </summary>
    public static class ServerTexts
    {
        public static readonly string[] Supported = { "es", "en", "pt" };

        /// <summary>ES: Deja el idioma en es | en | pt (es si viene raro o vacío).</summary>
        public static string Normalize(string? language)
        {
            var l = (language ?? "").Trim().ToLowerInvariant();
            if (l.Length >= 2) l = l[..2];
            return Supported.Contains(l) ? l : "es";
        }

        private static readonly string[][] Months =
        {
            new[] { "ene", "feb", "mar", "abr", "may", "jun", "jul", "ago", "sep", "oct", "nov", "dic" },
            new[] { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" },
            new[] { "jan", "fev", "mar", "abr", "mai", "jun", "jul", "ago", "set", "out", "nov", "dez" },
        };

        private static int Index(string lang) => lang switch { "en" => 1, "pt" => 2, _ => 0 };

        public static string Date(string lang, DateTime d) => lang == "en"
            ? $"{Months[1][d.Month - 1]} {d.Day}, {d.Year}"
            : $"{d.Day} {Months[Index(lang)][d.Month - 1]} {d.Year}";

        // ── Recordatorios ─────────────────────────────────────────────

        public static string SessionReminderTitle(string lang, DateTime scheduled) => lang switch
        {
            "en" => $"You train today at {scheduled:HH:mm}",
            "pt" => $"Hoje você treina às {scheduled:HH:mm}",
            _ => $"Hoy entrenas a las {scheduled:HH:mm}",
        };

        public static string SessionReminderBody(string lang) => lang switch
        {
            "en" => "Your session is scheduled for today. Tap to see it and get your balls ready.",
            "pt" => "Sua sessão de hoje está programada. Toque para vê-la e prepare suas bolas.",
            _ => "Tu sesión de hoy está programada. Toca para verla y prepara tus bolas.",
        };

        public static string WellnessReminderTitle(string lang) => lang switch
        {
            "en" => "How did you wake up today?",
            "pt" => "Como você amanheceu hoje?",
            _ => "¿Cómo amaneciste hoy?",
        };

        public static string WellnessReminderBody(string lang) => lang switch
        {
            "en" => "Answer your daily wellness check: it tells your coach how you arrive to training.",
            "pt" => "Responda seu bem-estar diário: ele conta ao seu treinador como você chega ao treino.",
            _ => "Responde tu bienestar diario: le cuenta a tu entrenador cómo llegas al entrenamiento.",
        };

        // ── Competencias ──────────────────────────────────────────────

        public static string ConvocationTitle(string lang, string competition) => lang switch
        {
            "en" => $"Call-up: {competition}",
            "pt" => $"Convocação: {competition}",
            _ => $"Convocatoria: {competition}",
        };

        public static string ConvocationBody(string lang, string byName, string competition, DateTime date, string? place)
        {
            var at = string.IsNullOrWhiteSpace(place)
                ? ""
                : lang switch { "en" => $" in {place}", "pt" => $" em {place}", _ => $" en {place}" };
            return lang switch
            {
                "en" => $"{byName} called you up for {competition} on {Date(lang, date)}{at}.",
                "pt" => $"{byName} convocou você para {competition} em {Date(lang, date)}{at}.",
                _ => $"{byName} te convocó a {competition} el {Date(lang, date)}{at}.",
            };
        }

        public static string CompetitionCancelledTitle(string lang) => lang switch
        {
            "en" => "Competition cancelled",
            "pt" => "Competição cancelada",
            _ => "Competencia cancelada",
        };

        public static string CompetitionCancelledBody(string lang, string competition, DateTime date) => lang switch
        {
            "en" => $"{competition} ({Date(lang, date)}) was cancelled.",
            "pt" => $"{competition} ({Date(lang, date)}) foi cancelada.",
            _ => $"{competition} ({Date(lang, date)}) fue cancelada.",
        };

        public static string ResultTitle(string lang, string competition) => lang switch
        {
            "en" => $"Result: {competition}",
            "pt" => $"Resultado: {competition}",
            _ => $"Resultado: {competition}",
        };

        /// <summary>ES: "medalla de oro" / "puesto 4" / "participación", según el resultado.</summary>
        public static string ResultWhat(string lang, string medal, int? position)
        {
            if (medal == "participacion")
            {
                if (position is { } p)
                    return lang switch { "en" => $"place {p}", "pt" => $"{p}º lugar", _ => $"puesto {p}" };
                return lang switch { "en" => "participation", "pt" => "participação", _ => "participación" };
            }
            var name = (lang, medal) switch
            {
                ("en", "oro") => "gold", ("en", "plata") => "silver", ("en", "bronce") => "bronze",
                ("pt", "oro") => "ouro", ("pt", "plata") => "prata", ("pt", "bronce") => "bronze",
                _ => medal,
            };
            return lang switch
            {
                "en" => $"{name} medal",
                "pt" => $"medalha de {name}",
                _ => $"medalla de {name}",
            };
        }

        public static string ResultBody(string lang, string competition, string what) => lang switch
        {
            "en" => $"Your result in {competition} was recorded: {what}. It's already in your achievements.",
            "pt" => $"Seu resultado em {competition} foi registrado: {what}. Já está nas suas conquistas.",
            _ => $"Quedó registrado tu resultado en {competition}: {what}. Ya está en tu palmarés.",
        };
    }
}
