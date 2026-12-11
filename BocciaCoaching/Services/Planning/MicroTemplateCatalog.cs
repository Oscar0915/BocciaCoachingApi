using BocciaCoaching.Models.DTO.Planning;

namespace BocciaCoaching.Services.Planning
{
    /// <summary>
    /// ES: Plantillas de microciclo por defecto. "Ordinario" y "Choque" vienen del formato de
    /// microciclo de la Selección (hoja "Formato Macro" del Excel 2026, traducida del portugués):
    /// el VPM es el 100 % de una sesión, cada día toma un % de él, ese volumen se reparte entre
    /// Propulsión, SAREMAS+, 2x1 y Escenarios de juego, y dentro de cada componente entre sus
    /// ejercicios. El resto de tipos se derivan de esos dos según la periodización por bloques.
    /// El entrenador puede guardar su propia versión de cada una (CoachMicroTemplate).
    /// </summary>
    public static class MicroTemplateCatalog
    {
        public static readonly string[] Days = { "lunes", "martes", "miercoles", "jueves", "viernes", "sabado" };

        public static readonly Dictionary<string, string> DayLabels = new()
        {
            ["lunes"] = "Lunes", ["martes"] = "Martes", ["miercoles"] = "Miércoles",
            ["jueves"] = "Jueves", ["viernes"] = "Viernes", ["sabado"] = "Sábado",
        };

        public const string Propulsion = "propulsion";
        public const string Saremas = "saremas";
        public const string TwoByOne = "2x1";
        public const string Scenarios = "escenarios";

        public static readonly string[] ComponentKeys = { Propulsion, Saremas, TwoByOne, Scenarios };

        public static readonly Dictionary<string, string> ComponentNames = new()
        {
            [Propulsion] = "Propulsión",
            [Saremas] = "SAREMAS+",
            [TwoByOne] = "2x1",
            [Scenarios] = "Escenarios de juego",
        };

        /// <summary>ES: Tipos de microciclo con plantilla.</summary>
        public static readonly string[] TypeKeys =
            { "ordinario", "choque", "estabilizacion", "intensidad", "activacion", "competitivo", "recuperacion", "descarga", "evaluacion" };

        // ── Ejercicios (código, nombre en español, peso Ordinario, peso Choque) ──
        // Pesos = lanzamientos del lunes en el Excel (VMP 810).

        private static readonly (string Code, string Name, double Ord, double Cho)[] PropulsionSections =
        {
            ("CAD", "Cadencia", 20, 30),
            ("TRA", "Trayectoria", 21, 40),
            ("DIR", "Control de dirección", 30, 60),
            ("FUE", "Control de fuerza", 30, 40),
        };

        private static readonly (string Code, string Name, double Ord, double Cho)[] SaremasSections =
        {
            ("S", "Salida / apertura", 10, 20),
            ("Ap", "Aproximación", 10, 20),
            ("Rb", "Golpe / abrir por abajo", 10, 20),
            ("Ra", "Bola aérea", 10, 20),
            ("Rr", "Rastrera", 10, 20),
            ("Ez", "Empujar hacia adentro", 9, 20),
            ("Ef", "Empujar hacia afuera", 9, 20),
            ("El", "Empujar en la zona blanca", 9, 20),
            ("M", "Bola montada", 9, 20),
            ("At", "Tabla (banda)", 9, 20),
            ("Sa", "Pique aéreo", 9, 20),
            ("Sb", "Pique por abajo", 9, 10),
            ("+", "Penal / tie break", 9, 10),
            ("Lib", "Libre", 0, 15),
        };

        private static readonly (string Code, string Name, double Ord, double Cho)[] TwoByOneSections =
        {
            ("R-A", "Golpe – aproximación", 20, 22),
            ("Ap-M", "Aproximación – bola montada", 20, 20),
            ("Ez-M", "Empujar adentro – bola montada", 10, 20),
            ("Ap-Ez", "Aproximación – empujar adentro", 10, 20),
            ("M-S", "Bola montada – pique", 10, 20),
            ("Ez-Ra", "Empujar adentro – bola aérea", 10, 20),
            ("D-M", "Derribar – bola montada", 10, 20),
            ("Lib", "2x1 libre", 0, 0),
        };

        private static readonly (string Code, string Name, double Ord, double Cho)[] ScenarioSections =
        {
            ("C2", "Cambiar el punto", 20, 20),
            ("C3", "Sumar más puntos", 20, 20),
            ("C4", "Defender / cerrar el juego", 20, 20),
            ("JL", "Jugadas libres", 22, 22),
            ("PAR", "Parciales", 0, 0),
            ("OF", "Juego oficial", 0, 0),
        };

        private static List<MicroTemplateComponentDto> Components(bool shock)
        {
            MicroTemplateComponentDto Build(string key, (string Code, string Name, double Ord, double Cho)[] defs) => new()
            {
                Key = key,
                Name = ComponentNames[key],
                Sections = defs.Select(d => new MicroSectionWeightDto
                {
                    Code = d.Code,
                    Name = d.Name,
                    Weight = shock ? d.Cho : d.Ord,
                }).ToList(),
            };

            return new()
            {
                Build(Propulsion, PropulsionSections),
                Build(Saremas, SaremasSections),
                Build(TwoByOne, TwoByOneSections),
                Build(Scenarios, ScenarioSections),
            };
        }

        /// <summary>ES: Arma una plantilla: % por día, reparto por componente por día y diagonal.</summary>
        private static MicroTemplateDto Template(
            string key, string name, string description, double[] dayPercent, double[][] components, bool[] ownDiagonal, bool shock = false)
        {
            return new MicroTemplateDto
            {
                TypeKey = key,
                // Nombre vigente del tipo (back office); el texto entre paréntesis se conserva.
                Name = WithTypeName(key, name),
                Description = description,
                IsCustom = false,
                Days = Days.Select((d, i) => new MicroTemplateDayDto
                {
                    Day = d,
                    Percent = dayPercent[i],
                    OwnDiagonal = ownDiagonal[i],
                    Components = ComponentKeys.Select((k, j) => new MicroShareDto
                    {
                        Key = k,
                        Percent = components[Math.Min(i, components.Length - 1)][j],
                    }).ToList(),
                }).ToList(),
                Components = Components(shock),
            };
        }

        private static double[][] Same(double[] row) => Enumerable.Repeat(row, 6).ToArray();

        // Oponente a 3 m (false) o diagonal propia (true), como en el Excel: L, X, J oponente; M, V propia.
        private static readonly bool[] ExcelDiagonals = { false, true, false, false, true, false };

        public static MicroTemplateDto Default(string typeKey) => (typeKey ?? "").Trim().ToLowerInvariant() switch
        {
            "choque" => Template("choque", "Choque (volumen)",
                "Formato de la Selección: días al 70-80 % del VPM alternados con días suaves; énfasis en SAREMAS+ y propulsión.",
                new[] { 0.7, 0.3, 0.8, 0.3, 0.7, 0.0 },
                Same(new[] { 0.30, 0.45, 0.25, 0.0 }),
                ExcelDiagonals, shock: true),

            "estabilizacion" => Template("estabilizacion", "Estabilización",
                "Consolida lo trabajado: volumen medio (40-50 % del VPM) con los componentes equilibrados y técnica estable.",
                new[] { 0.5, 0.4, 0.5, 0.4, 0.4, 0.0 },
                Same(new[] { 0.25, 0.30, 0.25, 0.20 }),
                ExcelDiagonals),

            "intensidad" => Template("intensidad", "Intensidad",
                "Menos volumen y más intensidad: precisión con meta de aciertos, 2x1 y escenarios con presión de juego.",
                new[] { 0.5, 0.3, 0.6, 0.3, 0.5, 0.0 },
                Same(new[] { 0.15, 0.30, 0.25, 0.30 }),
                ExcelDiagonals),

            "activacion" => Template("activacion", "Activación",
                "Semana previa a la competencia: volumen moderado, más 2x1 y escenarios para llegar a punto.",
                new[] { 0.4, 0.3, 0.5, 0.3, 0.2, 0.0 },
                Same(new[] { 0.20, 0.30, 0.25, 0.25 }),
                new[] { false, true, false, true, false, false }),

            "competitivo" => Template("competitivo", "Competitivo",
                "Semana de competencia: sesiones cortas de activación y situaciones de juego. Los días de competencia quedan libres.",
                new[] { 0.3, 0.3, 0.2, 0.0, 0.0, 0.0 },
                Same(new[] { 0.15, 0.25, 0.20, 0.40 }),
                new[] { false, false, true, false, false, false }),

            "recuperacion" => Template("recuperacion", "Recuperación",
                "Regeneración: pocos lanzamientos, técnica básica en diagonal propia y sin presión de juego.",
                new[] { 0.3, 0.0, 0.3, 0.0, 0.3, 0.0 },
                Same(new[] { 0.40, 0.40, 0.20, 0.0 }),
                new[] { true, true, true, true, true, true }),

            "descarga" => Template("descarga", "Descarga",
                "Reduce el volumen para asimilar la carga de las semanas anteriores.",
                new[] { 0.4, 0.3, 0.4, 0.3, 0.0, 0.0 },
                Same(new[] { 0.25, 0.35, 0.25, 0.15 }),
                new[] { false, true, false, true, false, false }),

            "evaluacion" => Template("evaluacion", "Evaluación",
                "Semana de pruebas (fuerza, dirección, SAREMAS+): volumen moderado para evaluar descansado.",
                new[] { 0.4, 0.3, 0.4, 0.3, 0.2, 0.0 },
                Same(new[] { 0.30, 0.40, 0.20, 0.10 }),
                new[] { false, true, false, true, false, false }),

            _ => Template("ordinario", "Ordinario",
                "Formato de la Selección: volumen medio (40-60 % del VPM) con los cuatro componentes equilibrados.",
                new[] { 0.5, 0.4, 0.6, 0.4, 0.5, 0.0 },
                new[]
                {
                    new[] { 0.25, 0.30, 0.25, 0.20 }, // lunes
                    new[] { 0.20, 0.30, 0.30, 0.20 }, // martes
                    new[] { 0.10, 0.40, 0.30, 0.20 }, // miércoles
                    new[] { 0.20, 0.30, 0.30, 0.20 }, // jueves
                    new[] { 0.25, 0.25, 0.25, 0.25 }, // viernes
                    new[] { 0.25, 0.30, 0.25, 0.20 }, // sábado
                },
                ExcelDiagonals),
        };

        // ── Contexto del macrociclo ────────────────────────────────────────

        /// <summary>ES: VPM sugerido por categoría cuando el entrenador no ha definido el del atleta.</summary>
        public static int SuggestedVpm(string? category) => (category ?? "").Trim().ToUpperInvariant() switch
        {
            "BC1" => 750,
            "BC2" => 810,
            "BC3" => 600,
            "BC4" => 700,
            _ => 700,
        };

        private static string WithTypeName(string key, string name)
        {
            var current = PlanningNames.MicroName(key);
            var original = PlanningNames.Find(PlanningNames.Micro, key)?.Name;
            if (original == null || current == original) return name;
            var i = name.IndexOf(" (", StringComparison.Ordinal);
            return i > 0 ? current + name[i..] : current;
        }

        /// <summary>ES: Ajuste del VPM según la etapa (tipo de mesociclo o periodo de transición).</summary>
        public static (double Factor, string Label) StageFactor(string? mesocycleType, string? periodType)
        {
            if (Normalize(periodType) == "transicion")
                return (0.6, "Transición / recuperación");
            return Normalize(mesocycleType) switch
            {
                "acumulacion" => (1.0, $"{PlanningNames.MesoName("acumulacion")}: volumen alto"),
                "desarrollador" => (1.0, PlanningNames.MesoName("desarrollador")),
                "introductorio" => (0.9, PlanningNames.MesoName("introductorio")),
                "estabilizador" => (0.95, PlanningNames.MesoName("estabilizador")),
                "transformacion" => (0.95, $"{PlanningNames.MesoName("transformacion")}: más intensidad"),
                "precompetitivo" => (0.9, PlanningNames.MesoName("precompetitivo")),
                "realizacion" => (0.85, $"{PlanningNames.MesoName("realizacion")}: puesta a punto"),
                "competitivo" => (0.85, PlanningNames.MesoName("competitivo")),
                "recuperacion" => (0.7, PlanningNames.MesoName("recuperacion")),
                _ => (1.0, "Sin ajuste de etapa"),
            };
        }

        /// <summary>ES: Las semanas de carga suben de forma progresiva dentro del mesociclo (95 % → 100 %).</summary>
        public static double ProgressionFactor(string? mesocycleType, int weekInMeso, int mesoWeeks)
        {
            var loading = Normalize(mesocycleType) is "acumulacion" or "desarrollador" or "introductorio" or "transformacion";
            if (!loading || mesoWeeks <= 1) return 1.0;
            var k = Math.Clamp(weekInMeso, 1, mesoWeeks);
            return Math.Round(0.95 + 0.05 * (k - 1) / (mesoWeeks - 1), 3);
        }

        /// <summary>ES: Enfoque de la semana (multiplicadores Propulsión, SAREMAS+, 2x1, Escenarios).</summary>
        public static (double[] Tilt, string? Focus) MesocycleFocus(string? mesocycleType) => Normalize(mesocycleType) switch
        {
            "acumulacion" => (new[] { 1.2, 1.1, 0.9, 0.7 }, "Técnica de base: más propulsión y SAREMAS+"),
            "transformacion" => (new[] { 0.9, 1.0, 1.2, 1.1 }, "Técnica específica: más 2x1 y escenarios"),
            "realizacion" => (new[] { 0.7, 0.9, 1.1, 1.4 }, "Puesta a punto: prioridad a escenarios de juego"),
            "competitivo" or "precompetitivo" => (new[] { 0.8, 1.0, 1.1, 1.2 }, "Preparación competitiva"),
            _ => (new[] { 1.0, 1.0, 1.0, 1.0 }, null),
        };

        public static string Normalize(string? value)
        {
            var s = (value ?? "").Trim().ToLowerInvariant();
            return s.Replace("á", "a").Replace("é", "e").Replace("í", "i").Replace("ó", "o").Replace("ú", "u");
        }

        /// <summary>ES: Minutos estimados de una sesión según sus lanzamientos.</summary>
        public static int EstimatedDuration(int throws) => throws <= 0 ? 0 : Math.Clamp((int)Math.Round(throws * 0.22 + 20), 45, 180);

        /// <summary>
        /// ES: Reparte <paramref name="total"/> según los pesos con el método del mayor resto:
        /// la suma de las partes es exactamente el total.
        /// </summary>
        public static int[] Distribute(int total, IReadOnlyList<double> weights)
        {
            var result = new int[weights.Count];
            var sum = weights.Where(w => w > 0).Sum();
            if (total <= 0 || weights.Count == 0) return result;
            if (sum <= 0)
            {
                result[0] = total;
                return result;
            }

            var raw = weights.Select(w => w > 0 ? total * w / sum : 0).ToArray();
            for (var i = 0; i < raw.Length; i++) result[i] = (int)Math.Floor(raw[i]);
            var left = total - result.Sum();
            foreach (var i in Enumerable.Range(0, raw.Length)
                         .Where(i => weights[i] > 0)
                         .OrderByDescending(i => raw[i] - Math.Floor(raw[i]))
                         .ThenBy(i => i))
            {
                if (left <= 0) break;
                result[i]++;
                left--;
            }
            return result;
        }
    }
}
