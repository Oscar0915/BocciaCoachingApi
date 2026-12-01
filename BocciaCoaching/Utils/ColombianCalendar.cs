namespace BocciaCoaching.Utils
{
    /// <summary>
    /// ES: Días hábiles en Colombia (lunes a viernes sin festivos), para los plazos legales de las PQRS.
    /// Festivos según la Ley 51 de 1983 ("Ley Emiliani") y el calendario de Semana Santa:
    /// - Fijos: 1 ene, 1 may, 20 jul, 7 ago, 8 dic, 25 dic.
    /// - Trasladables al lunes siguiente: 6 ene, 19 mar, 29 jun, 15 ago, 12 oct, 1 nov, 11 nov.
    /// - Según la Pascua: Jueves y Viernes Santo; Ascensión, Corpus Christi y Sagrado Corazón (en lunes).
    /// </summary>
    public static class ColombianCalendar
    {
        private static readonly Dictionary<int, HashSet<DateTime>> Cache = new();
        private static readonly object CacheLock = new();

        public static bool IsBusinessDay(DateTime date)
        {
            var day = date.Date;
            return day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !IsHoliday(day);
        }

        public static bool IsHoliday(DateTime date) => HolidaysOf(date.Year).Contains(date.Date);

        /// <summary>
        /// ES: Suma días hábiles. El día de inicio no cuenta (como en el cómputo de términos legales):
        /// una PQRS radicada el viernes con plazo de 1 día vence el lunes hábil siguiente.
        /// </summary>
        public static DateTime AddBusinessDays(DateTime start, int businessDays)
        {
            var day = start.Date;
            var added = 0;
            while (added < businessDays)
            {
                day = day.AddDays(1);
                if (IsBusinessDay(day))
                    added++;
            }
            return day;
        }

        /// <summary>ES: Días hábiles entre dos fechas (excluye <paramref name="from"/>, incluye <paramref name="to"/>). Negativo si to &lt; from.</summary>
        public static int BusinessDaysBetween(DateTime from, DateTime to)
        {
            var start = from.Date;
            var end = to.Date;
            if (start == end) return 0;

            var sign = end > start ? 1 : -1;
            var (a, b) = sign > 0 ? (start, end) : (end, start);
            var count = 0;
            for (var d = a.AddDays(1); d <= b; d = d.AddDays(1))
                if (IsBusinessDay(d))
                    count++;
            return sign * count;
        }

        public static IReadOnlyCollection<DateTime> HolidaysOf(int year)
        {
            lock (CacheLock)
            {
                if (!Cache.TryGetValue(year, out var holidays))
                {
                    holidays = BuildHolidays(year);
                    Cache[year] = holidays;
                }
                return holidays;
            }
        }

        private static HashSet<DateTime> BuildHolidays(int year)
        {
            var easter = EasterSunday(year);
            return new HashSet<DateTime>
            {
                // Fijos
                new(year, 1, 1), new(year, 5, 1), new(year, 7, 20),
                new(year, 8, 7), new(year, 12, 8), new(year, 12, 25),
                // Ley Emiliani: se trasladan al lunes siguiente
                NextMonday(new DateTime(year, 1, 6)),
                NextMonday(new DateTime(year, 3, 19)),
                NextMonday(new DateTime(year, 6, 29)),
                NextMonday(new DateTime(year, 8, 15)),
                NextMonday(new DateTime(year, 10, 12)),
                NextMonday(new DateTime(year, 11, 1)),
                NextMonday(new DateTime(year, 11, 11)),
                // Semana Santa
                easter.AddDays(-3), // Jueves Santo
                easter.AddDays(-2), // Viernes Santo
                // Según la Pascua, en lunes
                easter.AddDays(43), // Ascensión del Señor
                easter.AddDays(64), // Corpus Christi
                easter.AddDays(71)  // Sagrado Corazón
            };
        }

        private static DateTime NextMonday(DateTime date)
        {
            var offset = ((int)DayOfWeek.Monday - (int)date.DayOfWeek + 7) % 7;
            return date.AddDays(offset);
        }

        /// <summary>ES: Domingo de Pascua (algoritmo de Meeus/Jones/Butcher, calendario gregoriano).</summary>
        public static DateTime EasterSunday(int year)
        {
            var a = year % 19;
            var b = year / 100;
            var c = year % 100;
            var d = b / 4;
            var e = b % 4;
            var f = (b + 8) / 25;
            var g = (b - f + 1) / 3;
            var h = (19 * a + b - d - g + 15) % 30;
            var i = c / 4;
            var k = c % 4;
            var l = (32 + 2 * e + 2 * i - h - k) % 7;
            var m = (a + 11 * h + 22 * l) / 451;
            var month = (h + l - 7 * m + 114) / 31;
            var day = ((h + l - 7 * m + 114) % 31) + 1;
            return new DateTime(year, month, day);
        }
    }
}
