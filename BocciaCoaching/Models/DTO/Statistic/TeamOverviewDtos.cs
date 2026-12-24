namespace BocciaCoaching.Models.DTO.Statistic
{
    /// <summary>
    /// ES: Resumen transversal del equipo para Estadísticas › Resumen: cruza entrenamiento,
    /// bienestar y las tres pruebas (fuerza, dirección y SAREMAS+) en un período.
    /// Porcentajes en escala 0-100; SAREMAS+ como % de la nota máxima (nota / 5).
    /// </summary>
    public class TeamStatsOverviewDto
    {
        public Guid TeamId { get; set; }
        public DateTime From { get; set; }
        public DateTime To { get; set; }
        public int Days { get; set; }
        /// <summary>ES: "semana" o "mes": cómo se agrupan las series.</summary>
        public string BucketUnit { get; set; } = "semana";

        public OverviewKpisDto Kpis { get; set; } = new();
        public List<OverviewAlertDto> Alerts { get; set; } = new();
        public List<OverviewAthleteDto> Athletes { get; set; } = new();
        public List<OverviewBucketDto> Buckets { get; set; } = new();
        public List<OverviewMonthDto> Months { get; set; } = new();
        public List<OverviewImprovedDto> Improved { get; set; } = new();
        public List<OverviewRecentDto> Recent { get; set; } = new();
    }

    public class OverviewKpisDto
    {
        public int Athletes { get; set; }
        /// <summary>ES: Con actividad (sesión, bienestar o evaluación) en los últimos 30 días.</summary>
        public int ActiveAthletes { get; set; }
        public int SessionsDone { get; set; }
        public int SessionsMissed { get; set; }
        public double? Compliance { get; set; }
        public double? CompliancePrevious { get; set; }
        public double Hours { get; set; }
        /// <summary>ES: Carga semanal media por atleta (RPE × minutos, UA).</summary>
        public double? WeeklyLoad { get; set; }
        public double? Wellness { get; set; }
        public double? WellnessResponse { get; set; }
        public double? Strength { get; set; }
        public double? StrengthPrevious { get; set; }
        public double? Direction { get; set; }
        public double? DirectionPrevious { get; set; }
        public double? Saremas { get; set; }
        public double? SaremasPrevious { get; set; }
    }

    public class OverviewAlertDto
    {
        /// <summary>ES: red | yellow | green.</summary>
        public string Level { get; set; } = "yellow";
        public Guid AthleteId { get; set; }
        public string AthleteName { get; set; } = string.Empty;
        /// <summary>ES: Texto sin el nombre del atleta (la app lo antepone en negrita).</summary>
        public string Message { get; set; } = string.Empty;
        /// <summary>ES: Código de la alerta para que la app la traduzca (wellnessRisk, loadPeak, lowCompliance, noEvaluations, staleEvaluation, improved).</summary>
        public string Code { get; set; } = string.Empty;
        /// <summary>ES: Valores de la alerta en formato neutro (punto decimal), según el código.</summary>
        public Dictionary<string, string> Args { get; set; } = new();
    }

    public class OverviewAthleteDto
    {
        public Guid AthleteId { get; set; }
        public string Name { get; set; } = string.Empty;
        public double? Compliance { get; set; }
        public int SessionsDone { get; set; }
        public int SessionsDue { get; set; }
        /// <summary>ES: Carga aguda (7 días) / crónica (promedio semanal de 28 días).</summary>
        public double? Acwr { get; set; }
        public double? Wellness7 { get; set; }
        public int WellnessRed7 { get; set; }
        public double? Strength { get; set; }
        public double? Direction { get; set; }
        public double? Saremas { get; set; }
        public DateTime? LastEvaluation { get; set; }
    }

    public class OverviewBucketDto
    {
        public DateTime Start { get; set; }
        public string Label { get; set; } = string.Empty;
        public int SessionsDone { get; set; }
        public int SessionsMissed { get; set; }
        public double? LoadPerAthlete { get; set; }
        public int WellnessGreen { get; set; }
        public int WellnessYellow { get; set; }
        public int WellnessRed { get; set; }
        public double? WellnessResponse { get; set; }
        public double? RpePlanned { get; set; }
        public double? RpeReported { get; set; }
        public double? TrainingHits { get; set; }
    }

    public class OverviewMonthDto
    {
        public DateTime Month { get; set; }
        public string Label { get; set; } = string.Empty;
        public double? Strength { get; set; }
        public double? Direction { get; set; }
        public double? Saremas { get; set; }
        public int StrengthCount { get; set; }
        public int DirectionCount { get; set; }
        public int SaremasCount { get; set; }
    }

    public class OverviewImprovedDto
    {
        public Guid AthleteId { get; set; }
        public string Name { get; set; } = string.Empty;
        public double? Strength { get; set; }
        public double? Direction { get; set; }
        public double? Saremas { get; set; }
    }

    public class OverviewRecentDto
    {
        public DateTime Date { get; set; }
        public Guid AthleteId { get; set; }
        public string AthleteName { get; set; } = string.Empty;
        /// <summary>ES: Fuerza | Dirección | SAREMAS+.</summary>
        public string Test { get; set; } = string.Empty;
        public double Value { get; set; }
    }
}
