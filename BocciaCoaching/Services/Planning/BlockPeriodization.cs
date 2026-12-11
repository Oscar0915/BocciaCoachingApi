namespace BocciaCoaching.Services.Planning
{
    /// <summary>
    /// ES: Planificación por bloques (modelo ATR de Issurin / Kaverin).
    /// <para>
    /// La temporada se divide en <b>etapas</b> que terminan en una competencia objetivo (o en un
    /// control si no hay competencias). Cada etapa encadena tres mesociclos-bloque de cargas
    /// concentradas:
    /// <list type="bullet">
    /// <item><b>Acumulación</b> (2-6 semanas): volumen alto, capacidades básicas y técnica general.
    /// Tiene el efecto residual más largo, por eso va primero.</item>
    /// <item><b>Transformación</b> (2-4 semanas): menos volumen y más intensidad; capacidades
    /// específicas del deporte (precisión, táctica, lanzamientos a ritmo de competencia).</item>
    /// <item><b>Realización</b> (1-2 semanas + competencia): descarga (tapering), modelación de la
    /// competencia y pico de rendimiento.</item>
    /// </list>
    /// Una etapa dura idealmente 6-10 semanas para que los efectos residuales de los bloques previos
    /// sigan vigentes en la competencia; ventanas más largas se dividen en varias etapas que
    /// terminan en un control. Tras la última competencia viene un bloque de recuperación
    /// (transición).
    /// </para>
    /// </summary>
    public static class BlockPeriodization
    {
        public const string Model = "bloques";
        public const string ClassicModel = "clasico";

        public const string Accumulation = "acumulacion";
        public const string Transmutation = "transformacion";
        public const string Realization = "realizacion";
        public const string Recovery = "recuperacion";

        public static readonly HashSet<string> BlockTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            Accumulation, Transmutation, Realization
        };

        /// <summary>Etapa máxima antes de partirla (semanas sin contar la realización).</summary>
        private const int MaxPrepWeeks = 10;

        public sealed record Week(DateTime Start, DateTime End);

        public sealed class WeekPlan
        {
            public int Stage { get; init; }
            public string Block { get; init; } = Accumulation;
            public string MicroType { get; init; } = "ordinario";
            public bool IsCompetition { get; init; }
        }

        public sealed class StagePlan
        {
            public int Number { get; init; }
            public int FirstWeek { get; init; }
            public int LastWeek { get; init; }
            public string Name { get; init; } = string.Empty;
            public bool IsRecovery { get; init; }
        }

        public sealed class Plan
        {
            public List<WeekPlan> Weeks { get; } = new();
            public List<StagePlan> Stages { get; } = new();
        }

        /// <summary>Calcula el plan ATR semana a semana.</summary>
        public static Plan Build(IReadOnlyList<Week> weeks, IEnumerable<(string Name, string Type, DateTime Start, DateTime End)> events)
        {
            var plan = new Plan();
            var n = weeks.Count;
            if (n == 0) return plan;

            var competitions = events.Where(e => e.Type == "competencia").OrderBy(e => e.Start).ToList();
            bool IsComp(int i) => competitions.Any(c => c.Start.Date <= weeks[i].End.Date && c.End.Date >= weeks[i].Start.Date);
            string? CompName(int i) => competitions.FirstOrDefault(c => c.Start.Date <= weeks[i].End.Date && c.End.Date >= weeks[i].Start.Date).Name;

            // Ventanas competitivas: semanas con competencia separadas por máximo 1 semana libre.
            var clusters = new List<(int From, int To)>();
            for (var i = 0; i < n; i++)
            {
                if (!IsComp(i)) continue;
                if (clusters.Count > 0 && i - clusters[^1].To <= 2)
                    clusters[^1] = (clusters[^1].From, i);
                else
                    clusters.Add((i, i));
            }

            var slots = new WeekPlan?[n];
            var stageNumber = 0;
            var cursor = 0;

            void AddStage(int from, int to, string name, bool recovery = false)
            {
                plan.Stages.Add(new StagePlan
                {
                    Number = ++stageNumber, FirstWeek = from, LastWeek = to, Name = name, IsRecovery = recovery
                });
            }

            void Fill(int from, int count, string block, Func<int, int, string> microType)
            {
                for (var j = 0; j < count; j++)
                {
                    var i = from + j;
                    slots[i] = new WeekPlan
                    {
                        Stage = stageNumber, Block = block, MicroType = microType(j, count), IsCompetition = IsComp(i)
                    };
                }
            }

            // Una etapa ATR de [from, to]; las últimas `realization` semanas son la realización.
            void AtrStage(int from, int to, int realization, string name, bool endsInCompetition)
            {
                AddStage(from, to, name);
                var length = to - from + 1;
                realization = Math.Clamp(realization, 1, length);
                var prep = length - realization;
                var transmutation = prep <= 1 ? prep : Math.Clamp((int)Math.Round(prep * 0.4), 1, 4);
                var accumulation = prep - transmutation;

                Fill(from, accumulation, Accumulation, (j, len) =>
                    len >= 4 && j == len - 1 ? "descarga" : j == 0 ? "ordinario" : "choque");
                Fill(from + accumulation, transmutation, Transmutation, (_, _) => "intensidad");
                Fill(from + accumulation + transmutation, realization, Realization, (j, len) =>
                {
                    var i = from + accumulation + transmutation + j;
                    if (IsComp(i)) return "competitivo";
                    return endsInCompetition ? "activacion" : (j == len - 1 ? "evaluacion" : "activacion");
                });
            }

            // Prepara [from, to] terminando en la(s) competencia(s) de [compFrom, to].
            void PrepareTowards(int from, int compFrom, int to, string target)
            {
                // Bloques largos: etapas intermedias de 8 semanas que terminan en un control.
                while (compFrom - from > MaxPrepWeeks + 1)
                {
                    AtrStage(from, from + 7, 1, "Etapa de control", endsInCompetition: false);
                    from += 8;
                }
                var compWeeks = to - compFrom + 1;
                var preWeeks = compFrom - from;
                var realization = compWeeks + (preWeeks >= 3 ? 1 : 0);
                AtrStage(from, to, realization, target, endsInCompetition: true);
            }

            if (clusters.Count == 0)
            {
                // Sin competencias: etapas de ~8 semanas que terminan en un control.
                while (cursor < n)
                {
                    var remaining = n - cursor;
                    var length = remaining <= MaxPrepWeeks + 1 ? remaining : 8;
                    AtrStage(cursor, cursor + length - 1, 1, "Etapa de control", endsInCompetition: false);
                    cursor += length;
                }
            }
            else
            {
                for (var c = 0; c < clusters.Count; c++)
                {
                    var (compFrom, compTo) = clusters[c];
                    var target = CompName(compFrom) ?? "Competencia";

                    // Tras una competencia intermedia, una semana de recuperación si hay espacio.
                    if (c > 0 && compFrom - cursor >= 5)
                    {
                        AddStage(cursor, cursor, "Recuperación", recovery: true);
                        Fill(cursor, 1, Recovery, (_, _) => "recuperacion");
                        cursor++;
                    }

                    if (compFrom < cursor)
                    {
                        // Competencias muy seguidas: todo queda en realización.
                        AddStage(cursor, compTo, target);
                        Fill(cursor, compTo - cursor + 1, Realization, (j, _) => IsComp(cursor + j) ? "competitivo" : "activacion");
                    }
                    else
                    {
                        PrepareTowards(cursor, compFrom, compTo, target);
                    }
                    cursor = compTo + 1;
                }

                // Después de la última competencia: transición / recuperación.
                if (cursor < n)
                {
                    AddStage(cursor, n - 1, "Transición", recovery: true);
                    Fill(cursor, n - cursor, Recovery, (_, _) => "recuperacion");
                }
            }

            for (var i = 0; i < n; i++)
                plan.Weeks.Add(slots[i] ?? new WeekPlan { Stage = stageNumber, Block = Accumulation, MicroType = "ordinario" });
            return plan;
        }

        /// <summary>ES: Nombre vigente del bloque (el administrador puede cambiarlo en el back office).</summary>
        public static string BlockLabel(string block) => PlanningNames.MesoName(block, block switch
        {
            Accumulation => "Acumulación",
            Transmutation => "Transformación",
            Realization => "Realización",
            _ => "Recuperación"
        });

        public static string? Objective(string block) => block switch
        {
            Accumulation => "Volumen alto: capacidades básicas, condición general y técnica de base (efecto residual largo)",
            Transmutation => "Más intensidad y menos volumen: precisión, táctica y lanzamientos a ritmo de competencia",
            Realization => "Descarga y modelación competitiva: afinar estrategia, confianza y pico de rendimiento",
            Recovery => "Recuperación y regeneración física y mental",
            _ => null
        };
    }
}
