using BocciaCoaching.Models.DTO.General;

namespace BocciaCoaching.Models.DTO.Admin
{
    /// <summary>ES: Tipos de evaluación que se cuentan en los indicadores.</summary>
    public static class EvaluationKinds
    {
        public const string Strength = "strength";
        public const string Direction = "direction";
        public const string Saremas = "saremas";

        public static readonly string[] All = [Strength, Direction, Saremas];

        public static string Label(string kind) => kind switch
        {
            Strength => "Control de fuerza",
            Direction => "Control de dirección",
            Saremas => "SAREMAS+",
            _ => kind
        };

        /// <summary>Lanzamientos esperados por atleta en cada prueba.</summary>
        public static int ThrowsPerAthlete(string kind) => kind == Saremas ? 28 : 36;
    }

    /// <summary>ES: Estados normalizados (fuerza/dirección usan A/T/C y SAREMAS+ Active/Completed/Cancelled).</summary>
    public static class EvaluationStates
    {
        public const string Pending = "pending";
        public const string Completed = "completed";
        public const string Cancelled = "cancelled";

        public static readonly string[] PendingRaw = ["A", "Active"];
        public static readonly string[] CompletedRaw = ["T", "Completed"];
        public static readonly string[] CancelledRaw = ["C", "Cancelled"];

        public static string Normalize(string? raw) => raw switch
        {
            "A" or "Active" => Pending,
            "T" or "Completed" => Completed,
            "C" or "Cancelled" => Cancelled,
            _ => raw?.ToLowerInvariant() ?? string.Empty
        };

        public static string[]? RawFor(string? state) => state switch
        {
            Pending => PendingRaw,
            Completed => CompletedRaw,
            Cancelled => CancelledRaw,
            _ => null
        };
    }

    /// <summary>ES: Rango de fechas opcional (sobre la fecha de la evaluación / creación).</summary>
    public class IndicatorsRangeQuery
    {
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
    }

    public class AppIndicatorsDto
    {
        public DateTime GeneratedAt { get; set; }
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }

        public List<EvaluationKindIndicatorDto> Evaluations { get; set; } = new();
        public int TotalEvaluations { get; set; }
        public int PendingEvaluations { get; set; }
        public int CompletedEvaluations { get; set; }
        public int CancelledEvaluations { get; set; }

        public int TotalTeams { get; set; }
        public int ActiveTeams { get; set; }
        public int TeamsWithEvaluations { get; set; }
        public int Coaches { get; set; }
        public int Athletes { get; set; }

        public int TotalMacrocycles { get; set; }
        public int ActiveMacrocycles { get; set; }
        public int FinishedMacrocycles { get; set; }
        public int UpcomingMacrocycles { get; set; }

        public Dictionary<string, int> TrainingSessionsByStatus { get; set; } = new();
        public int TotalTrainingSessions { get; set; }

        public int WellnessAssessments { get; set; }
        public int WellnessLast7Days { get; set; }
        public int AthletesReportingWellness30Days { get; set; }

        /// <summary>Evaluaciones creadas por mes (últimos 12 meses), por tipo.</summary>
        public List<MonthlyEvaluationsDto> Monthly { get; set; } = new();
    }

    public class EvaluationKindIndicatorDto
    {
        public string Kind { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public int Total { get; set; }
        public int Pending { get; set; }
        public int Completed { get; set; }
        public int Cancelled { get; set; }
        /// <summary>Porcentaje 0-100 de evaluaciones terminadas sobre las no canceladas.</summary>
        public double CompletionRate { get; set; }
        public int CompletedLast30Days { get; set; }
        public int AthletesEvaluated { get; set; }
        public int TeamsEvaluated { get; set; }
        /// <summary>Pendientes sin actividad desde hace más de 7 días.</summary>
        public int StalePending { get; set; }
    }

    public class MonthlyEvaluationsDto
    {
        /// <summary>Formato yyyy-MM.</summary>
        public string Month { get; set; } = string.Empty;
        public int Strength { get; set; }
        public int Direction { get; set; }
        public int Saremas { get; set; }
        public int Completed { get; set; }
    }

    /// <summary>ES: Filtros del listado de evaluaciones (<c>?kind=strength&amp;state=pending&amp;page=1</c>).</summary>
    public class AdminEvaluationQuery : PageQuery
    {
        /// <summary>strength, direction o saremas. Vacío = todas.</summary>
        public string? Kind { get; set; }

        /// <summary>pending, completed o cancelled. Vacío = todos.</summary>
        public string? State { get; set; }

        /// <summary>Busca en descripción, equipo y entrenador.</summary>
        public string? Search { get; set; }

        public Guid? TeamId { get; set; }
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }

        /// <summary>Solo pendientes sin actividad desde hace más de 7 días.</summary>
        public bool? Stale { get; set; }
    }

    public class AdminEvaluationItemDto
    {
        public Guid EvaluationId { get; set; }
        public string Kind { get; set; } = string.Empty;
        public string KindLabel { get; set; } = string.Empty;
        public string? Description { get; set; }
        public DateTime EvaluationDate { get; set; }
        public string State { get; set; } = string.Empty;
        public Guid TeamId { get; set; }
        public string? TeamName { get; set; }
        public Guid CoachId { get; set; }
        public string? CoachName { get; set; }
        public string? CoachEmail { get; set; }
        public int AthletesCount { get; set; }
        public int ThrowsCount { get; set; }
        public int ExpectedThrows { get; set; }
        /// <summary>0-100.</summary>
        public double Progress { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    /// <summary>ES: Filtros del listado de equipos con su actividad.</summary>
    public class AdminTeamActivityQuery : PageQuery
    {
        public string? Search { get; set; }

        /// <summary>true = solo equipos con alguna evaluación pendiente.</summary>
        public bool? WithPending { get; set; }

        /// <summary>evaluations (por defecto), pending, athletes, name o recent.</summary>
        public string? Sort { get; set; }

        /// <summary>ES: Filtra por país (ISO 3166-1 alfa-2).</summary>
        public string? CountryCode { get; set; }

        /// <summary>ES: Filtra por departamento/estado (ISO 3166-2).</summary>
        public string? SubdivisionCode { get; set; }
    }

    public class AdminTeamActivityDto
    {
        public Guid TeamId { get; set; }
        public string? TeamName { get; set; }
        public string? Country { get; set; }
        /// <summary>ES: Departamento/estado (nombre).</summary>
        public string? Region { get; set; }
        public string? CountryCode { get; set; }
        public string? SubdivisionCode { get; set; }
        public bool Active { get; set; }
        public string? CoachName { get; set; }
        public string? CoachEmail { get; set; }
        public int Athletes { get; set; }
        public int StrengthCompleted { get; set; }
        public int StrengthPending { get; set; }
        public int DirectionCompleted { get; set; }
        public int DirectionPending { get; set; }
        public int SaremasCompleted { get; set; }
        public int SaremasPending { get; set; }
        public int TotalEvaluations { get; set; }
        public DateTime? LastEvaluationAt { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    /// <summary>ES: Resultado de eliminar una evaluación desde el back office.</summary>
    public class AdminEvaluationDeletedDto
    {
        public Guid EvaluationId { get; set; }
        public string Kind { get; set; } = string.Empty;
        public string KindLabel { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? TeamName { get; set; }
        public int ThrowsDeleted { get; set; }
        public int AthletesDeleted { get; set; }
        public int StatisticsDeleted { get; set; }
    }
}
