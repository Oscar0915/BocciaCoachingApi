using BocciaCoaching.Infrastructure.Auth;

namespace BocciaCoaching.Services.Features
{
    /// <summary>
    /// ES: Definición de una funcionalidad de la app que se puede habilitar o bloquear por plan.
    /// </summary>
    /// <param name="Key">Clave estable (no cambiarla: es la que se guarda en los planes y usa la app).</param>
    /// <param name="Role">Rol que usa la funcionalidad (Coach o Athlete).</param>
    /// <param name="Group">Agrupación para mostrarla (Principal, Evaluaciones, Análisis, Planificación).</param>
    /// <param name="IsCore">Siempre habilitada: no se puede quitar desde un plan.</param>
    public sealed record FeatureDefinition(
        string Key,
        string Role,
        string Group,
        string Name,
        string Description,
        bool IsCore = false);

    /// <summary>
    /// ES: Catálogo de funcionalidades por rol. Es la única fuente de verdad: la API lo expone en
    /// <c>GET /api/v1/features/catalog</c>, el back office lo usa para armar los planes y la app
    /// para mostrar los candados. Para agregar una funcionalidad nueva basta con añadirla aquí
    /// (queda deshabilitada en los planes ya configurados hasta que el admin la marque).
    /// </summary>
    public static class FeatureCatalog
    {
        public const string GroupMain = "Principal";
        public const string GroupEvaluations = "Evaluaciones";
        public const string GroupAnalysis = "Análisis";
        public const string GroupPlanning = "Planificación";

        public static readonly IReadOnlyList<FeatureDefinition> All =
        [
            // ── Entrenador ─────────────────────────────────────────────
            new("coach.dashboard", AuthRoles.Coach, GroupMain, "Inicio",
                "Resumen del equipo, indicadores y actividad reciente.", IsCore: true),
            new("coach.teams", AuthRoles.Coach, GroupMain, "Equipos",
                "Crear, editar y cambiar entre equipos."),
            new("coach.athletes", AuthRoles.Coach, GroupMain, "Atletas",
                "Agregar atletas al equipo y ver su perfil."),
            new("coach.evaluations.strength", AuthRoles.Coach, GroupEvaluations, "Evaluación de fuerza",
                "Prueba de control de fuerza en la cancha."),
            new("coach.evaluations.direction", AuthRoles.Coach, GroupEvaluations, "Evaluación de dirección",
                "Prueba de control de dirección."),
            new("coach.evaluations.saremas", AuthRoles.Coach, GroupEvaluations, "Evaluación SAREMAS+",
                "Protocolo SAREMAS+ de 28 lanzamientos en 4 diagonales."),
            new("coach.statistics", AuthRoles.Coach, GroupAnalysis, "Estadísticas",
                "Estadísticas y comparativos del equipo y de cada atleta."),
            new("coach.body_map", AuthRoles.Coach, GroupAnalysis, "Mapa corporal",
                "Mapa corporal interactivo de músculos."),
            new("coach.wellness.team", AuthRoles.Coach, GroupAnalysis, "Bienestar del equipo",
                "Resumen diario del bienestar (McLean) de los atletas."),
            new("coach.planning.macrocycles", AuthRoles.Coach, GroupPlanning, "Macrociclos",
                "Planificación de la temporada por macrociclos y microciclos."),
            new("coach.planning.macrocycles.export", AuthRoles.Coach, GroupPlanning, "Exportar macrociclo a Excel",
                "Descargar el macrociclo en formato Excel."),
            new("coach.planning.training", AuthRoles.Coach, GroupPlanning, "Entrenamiento",
                "Sesiones de entrenamiento por microciclo."),

            // ── Deportista ─────────────────────────────────────────────
            new("athlete.dashboard", AuthRoles.Athlete, GroupMain, "Inicio",
                "Resumen personal, próximas sesiones y efectividad.", IsCore: true),
            new("athlete.wellness.daily", AuthRoles.Athlete, GroupMain, "Cuestionario diario de bienestar",
                "Registro diario obligatorio de bienestar.", IsCore: true),
            new("athlete.calendar", AuthRoles.Athlete, GroupMain, "Mi calendario",
                "Calendario de sesiones de entrenamiento asignadas."),
            new("athlete.statistics", AuthRoles.Athlete, GroupAnalysis, "Mis estadísticas",
                "Resultados y evolución de las evaluaciones."),
            new("athlete.wellness.history", AuthRoles.Athlete, GroupAnalysis, "Mi bienestar",
                "Historial y tendencia de bienestar."),
            new("athlete.body_map", AuthRoles.Athlete, GroupAnalysis, "Mapa corporal",
                "Mapa corporal interactivo de músculos."),
        ];

        private static readonly Dictionary<string, FeatureDefinition> ByKey =
            All.ToDictionary(f => f.Key, StringComparer.OrdinalIgnoreCase);

        public static FeatureDefinition? Find(string? key)
            => key is not null && ByKey.TryGetValue(key, out var feature) ? feature : null;

        public static bool Exists(string? key) => Find(key) is not null;
    }
}
