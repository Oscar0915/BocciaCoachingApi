using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Statistic;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Services.Statistics;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Models.DTO.Planning
{
    /// <summary>ES: Alerta para el entrenador al planificar una sesión o una semana.</summary>
    public sealed class PlanningAlertDto
    {
        /// <summary>ES: critical | warning | info | focus</summary>
        public string Severity { get; set; } = "info";

        /// <summary>ES: salud | evaluacion | datos</summary>
        public string Category { get; set; } = "salud";
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;

        /// <summary>ES: Qué hacer en la sesión.</summary>
        public string? Suggestion { get; set; }

        /// <summary>ES: Componente al que conviene dar más peso (propulsion | saremas | 2x1 | escenarios).</summary>
        public string? ComponentKey { get; set; }
    }

    /// <summary>ES: Bienestar más reciente del atleta (cuestionario McLean).</summary>
    public sealed class PlanningReadinessDto
    {
        public DateTime Date { get; set; }
        /// <summary>ES: Green | Yellow | Red</summary>
        public string? Level { get; set; }
        public int TotalScore { get; set; }
        public int Sleep { get; set; }
        public int Stress { get; set; }
        public int Fatigue { get; set; }
        public int MusclePain { get; set; }
        public int Mood { get; set; }
        public int DaysAgo { get; set; }
    }

    /// <summary>ES: Alertas de planificación de un atleta para una fecha.</summary>
    public sealed class PlanningAlertsDto
    {
        public Guid AthleteId { get; set; }
        public DateTime Date { get; set; }
        public PlanningReadinessDto? Readiness { get; set; }

        /// <summary>
        /// ES: Factor de volumen sugerido por el estado de salud (1 = sin cambio; 0,6 = bajar 40 %).
        /// </summary>
        public double SuggestedLoadFactor { get; set; } = 1.0;

        /// <summary>ES: Componentes a reforzar según las evaluaciones (más bajos primero).</summary>
        public List<string> FocusComponents { get; set; } = new();
        public List<PlanningAlertDto> Alerts { get; set; } = new();
    }
}

namespace BocciaCoaching.Services.Planning
{
    using BocciaCoaching.Models.DTO.Planning;

    public interface IPlanningAlertsService
    {
        Task<PlanningAlertsDto> ForAthleteAsync(Guid athleteId, DateTime date, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Alertas al planificar: estado de salud del atleta (cuestionario de bienestar McLean) e
    /// histórico de sus evaluaciones (fuerza, dirección y SAREMAS+), para cuidar la carga y
    /// reforzar lo que salió bajo.
    /// </summary>
    public sealed class PlanningAlertsService(
        ApplicationDbContext context,
        IMyEvaluationsService evaluations,
        ILogger<PlanningAlertsService> logger) : IPlanningAlertsService
    {
        /// <summary>ES: Efectividad por debajo de la cual una distancia se considera baja (%).</summary>
        private const double LowEffectiveness = 50;

        /// <summary>ES: Promedio SAREMAS+ (0-5) por debajo del cual un componente técnico es bajo.</summary>
        private const double LowSaremas = 2.5;

        public async Task<PlanningAlertsDto> ForAthleteAsync(Guid athleteId, DateTime date, CancellationToken ct = default)
        {
            var day = date.Date;
            var result = new PlanningAlertsDto { AthleteId = athleteId, Date = day };
            try
            {
                await HealthAsync(result, athleteId, day, ct);
            }
            catch (Exception e)
            {
                logger.LogWarning(e, "No se pudo revisar el bienestar del atleta {Athlete}", athleteId);
            }
            try
            {
                await EvaluationsAsync(result, athleteId, day, ct);
            }
            catch (Exception e)
            {
                logger.LogWarning(e, "No se pudieron revisar las evaluaciones del atleta {Athlete}", athleteId);
            }

            var order = new Dictionary<string, int> { ["critical"] = 0, ["warning"] = 1, ["focus"] = 2, ["info"] = 3 };
            result.Alerts = result.Alerts.OrderBy(a => order.GetValueOrDefault(a.Severity, 4)).ToList();
            return result;
        }

        // ── Salud ────────────────────────────────────────────────────────

        private async Task HealthAsync(PlanningAlertsDto result, Guid athleteId, DateTime day, CancellationToken ct)
        {
            // Para fechas futuras se usa lo último que se sabe (hasta hoy).
            var reference = day > DateTime.Today ? DateTime.Today : day;
            var rows = await context.DailyWellnessAssessments.AsNoTracking()
                .Where(w => w.AthleteId == athleteId && w.ScaleVersion == DailyWellness.McLeanScaleVersion
                            && w.AssessmentDate <= reference && w.AssessmentDate >= reference.AddDays(-28))
                .OrderByDescending(w => w.AssessmentDate)
                .Select(w => new
                {
                    w.AssessmentDate, w.ReadinessLevel, w.TotalScore, w.Sleep, w.Stress, w.Fatigue, w.MusclePain, w.Mood,
                })
                .ToListAsync(ct);

            var last = rows.FirstOrDefault();
            if (last == null || (reference - last.AssessmentDate.Date).TotalDays > 3)
            {
                result.Alerts.Add(new PlanningAlertDto
                {
                    Severity = "info",
                    Category = "datos",
                    Title = "Sin bienestar reciente",
                    Message = last == null
                        ? "El atleta no ha respondido el cuestionario de bienestar en las últimas 4 semanas."
                        : $"El último cuestionario de bienestar es del {last.AssessmentDate:dd/MM}.",
                    Suggestion = "Pídele que lo responda antes de la sesión para ajustar la carga a cómo llega.",
                });
                if (last == null) return;
            }

            var daysAgo = (int)(reference - last.AssessmentDate.Date).TotalDays;
            result.Readiness = new PlanningReadinessDto
            {
                Date = last.AssessmentDate,
                Level = last.ReadinessLevel,
                TotalScore = last.TotalScore,
                Sleep = last.Sleep,
                Stress = last.Stress,
                Fatigue = last.Fatigue,
                MusclePain = last.MusclePain,
                Mood = last.Mood,
                DaysAgo = daysAgo,
            };
            var when = daysAgo == 0 ? "hoy" : daysAgo == 1 ? "ayer" : $"hace {daysAgo} días";

            if (daysAgo <= 3)
            {
                switch ((last.ReadinessLevel ?? "").Trim().ToLowerInvariant())
                {
                    case "red":
                        result.SuggestedLoadFactor = 0.6;
                        result.Alerts.Add(new PlanningAlertDto
                        {
                            Severity = "critical",
                            Category = "salud",
                            Title = "Bienestar en rojo",
                            Message = $"Respondió {when} con {last.TotalScore}/25: no está en condiciones de una sesión exigente.",
                            Suggestion = "Baja el volumen cerca de un 40 %, evita trabajo de alta intensidad y prioriza técnica suave o una sesión regenerativa.",
                        });
                        break;
                    case "yellow":
                        result.SuggestedLoadFactor = 0.85;
                        result.Alerts.Add(new PlanningAlertDto
                        {
                            Severity = "warning",
                            Category = "salud",
                            Title = "Bienestar en amarillo",
                            Message = $"Respondió {when} con {last.TotalScore}/25.",
                            Suggestion = "Baja el volumen cerca de un 15 % y vigila la fatiga durante la sesión.",
                        });
                        break;
                }

                void Item(int value, string title, string message, string suggestion)
                {
                    if (value is > 0 and <= 2)
                        result.Alerts.Add(new PlanningAlertDto
                        {
                            Severity = value == 1 ? "warning" : "info",
                            Category = "salud",
                            Title = title,
                            Message = message,
                            Suggestion = suggestion,
                        });
                }

                Item(last.MusclePain, "Dolor muscular", $"Reportó dolor muscular ({last.MusclePain}/5) {when}.",
                    "Reduce la propulsión a distancia larga y las series largas; consulta si el dolor es localizado.");
                Item(last.Fatigue, "Fatiga alta", $"Reportó fatiga ({last.Fatigue}/5) {when}.",
                    "Pausas más largas entre tandas y menos lanzamientos seguidos.");
                Item(last.Sleep, "Durmió mal", $"Calidad de sueño {last.Sleep}/5 {when}.",
                    "Empieza con una activación más larga y deja lo de mayor precisión para la mitad de la sesión.");
                Item(last.Stress, "Estrés alto", $"Estrés {last.Stress}/5 {when}.",
                    "Incluye trabajo psicológico (respiración, rutina pre-lanzamiento) y evita escenarios de mucha presión.");
                Item(last.Mood, "Estado de ánimo bajo", $"Estado de ánimo {last.Mood}/5 {when}.",
                    "Propón ejercicios con metas alcanzables y retroalimentación positiva.");
            }

            // Tendencia: última semana contra las 3 anteriores.
            var recent = rows.Where(r => r.AssessmentDate >= reference.AddDays(-7)).Select(r => r.TotalScore).ToList();
            var before = rows.Where(r => r.AssessmentDate < reference.AddDays(-7)).Select(r => r.TotalScore).ToList();
            if (recent.Count >= 2 && before.Count >= 3)
            {
                var drop = before.Average() - recent.Average();
                if (drop >= 3)
                {
                    result.SuggestedLoadFactor = Math.Min(result.SuggestedLoadFactor, 0.9);
                    result.Alerts.Add(new PlanningAlertDto
                    {
                        Severity = "warning",
                        Category = "salud",
                        Title = "El bienestar viene bajando",
                        Message = $"Promedio de la última semana {recent.Average():0.#}/25 contra {before.Average():0.#}/25 de las anteriores.",
                        Suggestion = "Puede haber carga acumulada: considera una semana o sesión de descarga.",
                    });
                }
            }
        }

        // ── Evaluaciones ─────────────────────────────────────────────────

        private async Task EvaluationsAsync(PlanningAlertsDto result, Guid athleteId, DateTime day, CancellationToken ct)
        {
            var res = await evaluations.GetAsync(athleteId, ct);
            var ev = res.Data;
            if (ev == null) return;

            var focus = new List<(string Key, double Score)>();
            DateTime? lastEval = new[]
            {
                ev.Strength.LastOrDefault()?.EvaluationDate,
                ev.Direction.LastOrDefault()?.EvaluationDate,
                ev.Saremas.LastOrDefault()?.EvaluationDate,
            }.Where(d => d != null).DefaultIfEmpty(null).Max();

            if (lastEval == null)
            {
                result.Alerts.Add(new PlanningAlertDto
                {
                    Severity = "info",
                    Category = "datos",
                    Title = "Sin evaluaciones",
                    Message = "El atleta no tiene evaluaciones terminadas de fuerza, dirección ni SAREMAS+.",
                    Suggestion = "Evalúalo para que el plan refuerce lo que más necesita.",
                });
                return;
            }
            if ((day - lastEval.Value.Date).TotalDays > 60)
                result.Alerts.Add(new PlanningAlertDto
                {
                    Severity = "info",
                    Category = "datos",
                    Title = "Evaluaciones desactualizadas",
                    Message = $"La última evaluación es del {lastEval:dd/MM/yyyy}.",
                    Suggestion = "Programa una evaluación para medir el progreso del mesociclo.",
                });

            // Fuerza (propulsión): distancia más baja y tendencia.
            if (ev.Strength.LastOrDefault() is { } s)
            {
                var dist = new[] { ("corta", s.ShortEffectiveness), ("media", s.MediumEffectiveness), ("larga", s.LongEffectiveness) }
                    .OrderBy(d => d.Item2).First();
                if (dist.Item2 < LowEffectiveness)
                {
                    focus.Add(("propulsion", dist.Item2));
                    result.Alerts.Add(new PlanningAlertDto
                    {
                        Severity = "focus",
                        Category = "evaluacion",
                        ComponentKey = "propulsion",
                        Title = $"Fuerza: distancia {dist.Item1} baja",
                        Message = $"En la prueba de fuerza del {s.EvaluationDate:dd/MM} logró {dist.Item2:0}% de efectividad a distancia {dist.Item1} (general {s.Effectiveness:0}%).",
                        Suggestion = $"Da más peso a la propulsión y monta los ejercicios a distancia {dist.Item1}.",
                    });
                }
                Trend(result, ev.Strength.Select(x => (x.EvaluationDate, x.Effectiveness)).ToList(), "fuerza", "propulsion");
            }

            // Dirección: desviación y distancia más baja.
            if (ev.Direction.LastOrDefault() is { } d)
            {
                var side = d.DeviatedRightPercentage >= d.DeviatedLeftPercentage
                    ? ("derecha", d.DeviatedRightPercentage)
                    : ("izquierda", d.DeviatedLeftPercentage);
                if (side.Item2 >= 60)
                {
                    focus.Add(("saremas", 100 - side.Item2));
                    result.Alerts.Add(new PlanningAlertDto
                    {
                        Severity = "focus",
                        Category = "evaluacion",
                        ComponentKey = "saremas",
                        Title = $"Dirección: se desvía a la {side.Item1}",
                        Message = $"En la prueba de dirección del {d.EvaluationDate:dd/MM} el {side.Item2:0}% de los fallos se fueron a la {side.Item1}.",
                        Suggestion = "Incluye ejercicios de precisión (SAREMAS+) con referencias de línea y corrige la alineación del lanzamiento.",
                    });
                }
                var dist = new[] { ("corta", d.ShortEffectiveness), ("media", d.MediumEffectiveness), ("larga", d.LongEffectiveness) }
                    .OrderBy(x => x.Item2).First();
                if (dist.Item2 < LowEffectiveness)
                {
                    focus.Add(("saremas", dist.Item2));
                    result.Alerts.Add(new PlanningAlertDto
                    {
                        Severity = "focus",
                        Category = "evaluacion",
                        ComponentKey = "saremas",
                        Title = $"Dirección: distancia {dist.Item1} baja",
                        Message = $"Logró {dist.Item2:0}% de efectividad en dirección a distancia {dist.Item1}.",
                        Suggestion = $"Trabaja precisión a distancia {dist.Item1} en SAREMAS+.",
                    });
                }
                Trend(result, ev.Direction.Select(x => (x.EvaluationDate, x.Effectiveness)).ToList(), "dirección", "saremas");
            }

            // SAREMAS+: componentes técnicos más bajos.
            var weak = ev.SaremasComponents
                .Where(c => c.Throws >= 3 && c.Average < LowSaremas)
                .OrderBy(c => c.Average)
                .Take(2)
                .ToList();
            foreach (var c in weak)
            {
                focus.Add(("saremas", c.Average * 20));
                result.Alerts.Add(new PlanningAlertDto
                {
                    Severity = "focus",
                    Category = "evaluacion",
                    ComponentKey = "saremas",
                    Title = $"SAREMAS+: {c.Component} bajo",
                    Message = $"Promedio de {c.Average:0.0}/5 en {c.Throws} lanzamientos evaluados.",
                    Suggestion = $"Incluye ejercicios de {c.Component} en la parte principal de la sesión.",
                });
            }
            if (ev.Saremas.Count >= 2)
            {
                var a = ev.Saremas[^2].AverageScore;
                var b = ev.Saremas[^1].AverageScore;
                if (a - b >= 0.5)
                    result.Alerts.Add(new PlanningAlertDto
                    {
                        Severity = "warning",
                        Category = "evaluacion",
                        ComponentKey = "saremas",
                        Title = "SAREMAS+ bajó",
                        Message = $"El promedio pasó de {a:0.0} a {b:0.0} sobre 5 en la última evaluación.",
                        Suggestion = "Revisa la técnica con video y baja la exigencia hasta recuperar la precisión.",
                    });
            }

            result.FocusComponents = focus
                .GroupBy(f => f.Key)
                .OrderBy(g => g.Min(f => f.Score))
                .Select(g => g.Key)
                .ToList();
        }

        /// <summary>ES: Avisa si la efectividad cayó 10 puntos o más entre las dos últimas pruebas.</summary>
        private static void Trend(PlanningAlertsDto result, List<(DateTime Date, double Value)> list, string name, string key)
        {
            if (list.Count < 2) return;
            var prev = list[^2].Value;
            var last = list[^1].Value;
            if (prev - last < 10) return;
            result.Alerts.Add(new PlanningAlertDto
            {
                Severity = "warning",
                Category = "evaluacion",
                ComponentKey = key,
                Title = $"La {name} bajó",
                Message = $"La efectividad en {name} pasó de {prev:0}% a {last:0}% entre las dos últimas pruebas.",
                Suggestion = "Revisa si coincide con fatiga o un cambio técnico antes de subir la carga.",
            });
        }
    }
}
