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

        // ── Días de entrenamiento del atleta ──────────────────────────

        private static readonly string[][] Weekdays =
        {
            new[] { "lunes", "martes", "miércoles", "jueves", "viernes", "sábado", "domingo" },
            new[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" },
            new[] { "segunda", "terça", "quarta", "quinta", "sexta", "sábado", "domingo" },
        };

        /// <summary>ES: Nombre del día (1 = lunes … 7 = domingo).</summary>
        public static string Weekday(string lang, int dayOfWeek) => Weekdays[Index(lang)][Math.Clamp(dayOfWeek, 1, 7) - 1];

        public static string AvailabilityTitle(string lang, string name) => lang switch
        {
            "en" => $"{name} updated their training days",
            "pt" => $"{name} atualizou seus dias de treino",
            _ => $"{name} actualizó sus días de entrenamiento",
        };

        /// <summary>ES: "Ana puede entrenar 4 días a la semana: lunes, martes, jueves y sábado."</summary>
        public static string AvailabilityBody(string lang, string name, IReadOnlyList<int> availableDays)
        {
            var n = availableDays.Count;
            if (n == 0)
                return lang switch
                {
                    "en" => $"{name} has no training days available this week.",
                    "pt" => $"{name} não tem dias disponíveis para treinar.",
                    _ => $"{name} no tiene días disponibles para entrenar.",
                };
            if (n == 7)
                return lang switch
                {
                    "en" => $"{name} can train every day (7 days a week).",
                    "pt" => $"{name} pode treinar todos os dias (7 dias por semana).",
                    _ => $"{name} puede entrenar todos los días (7 días a la semana).",
                };
            var names = availableDays.Select(d => Weekday(lang, d)).ToList();
            var and = lang switch { "en" => "and", "pt" => "e", _ => "y" };
            var list = names.Count == 1 ? names[0] : $"{string.Join(", ", names.Take(names.Count - 1))} {and} {names[^1]}";
            return lang switch
            {
                "en" => $"{name} can train {n} {(n == 1 ? "day" : "days")} a week: {list}.",
                "pt" => $"{name} pode treinar {n} {(n == 1 ? "dia" : "dias")} por semana: {list}.",
                _ => $"{name} puede entrenar {n} {(n == 1 ? "día" : "días")} a la semana: {list}.",
            };
        }

        // ── Ranking ───────────────────────────────────────────────────

        public static string RankingTitle(string lang, bool world) => lang switch
        {
            "en" => world ? "The world ranking was updated" : "Your national ranking was updated",
            "pt" => world ? "O ranking mundial foi atualizado" : "Seu ranking nacional foi atualizado",
            _ => world ? "Se actualizó el ranking mundial" : "Se actualizó tu ranking nacional",
        };

        /// <summary>ES: "Estás en el puesto 14 de 47 en BC3 femenina. Subiste 3 puestos."</summary>
        public static string RankingBody(string lang, int position, int total, int? movement, string category, bool female)
        {
            var n = Math.Abs(movement ?? 0);
            return lang switch
            {
                "en" => $"You are number {position} of {total} in {category} {(female ? "female" : "male")}." +
                        (n == 0 ? "" : $" You moved {(movement > 0 ? "up" : "down")} {n} {(n == 1 ? "place" : "places")}."),
                "pt" => $"Você está na posição {position} de {total} em {category} {(female ? "feminino" : "masculino")}." +
                        (n == 0 ? "" : $" Você {(movement > 0 ? "subiu" : "desceu")} {n} {(n == 1 ? "posição" : "posições")}."),
                _ => $"Estás en el puesto {position} de {total} en {category} {(female ? "femenina" : "masculina")}." +
                     (n == 0 ? "" : $" {(movement > 0 ? "Subiste" : "Bajaste")} {n} {(n == 1 ? "puesto" : "puestos")}."),
            };
        }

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

        public static string GuestLinkedTitle(string lang, string athlete) => lang switch
        {
            "en" => $"{athlete} now has an account",
            "pt" => $"{athlete} já tem conta",
            _ => $"{athlete} ya tiene cuenta",
        };

        public static string GuestLinkedBody(string lang, string athlete, string competition) => lang switch
        {
            "en" => $"{athlete} joined {competition} with the email you entered. You can now include it in their training plan.",
            "pt" => $"{athlete} entrou em {competition} com o e-mail que você informou. Já pode incluí-la no macrociclo.",
            _ => $"{athlete} quedó en {competition} con el correo que escribiste. Ya puedes incluirla en su macrociclo.",
        };

        public static string PossibleAccountTitle(string lang, string name) => lang switch
        {
            "en" => $"{name} may have an account",
            "pt" => $"{name} pode ter conta",
            _ => $"{name} podría tener cuenta",
        };

        public static string PossibleAccountBody(string lang, string competition) => lang switch
        {
            "en" => $"A new account has the same name. Check whether it is the same person in {competition}.",
            "pt" => $"Uma conta nova tem o mesmo nome. Confira se é a mesma pessoa em {competition}.",
            _ => $"Hay una cuenta nueva con el mismo nombre. Revisa si es la misma persona en {competition}.",
        };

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
