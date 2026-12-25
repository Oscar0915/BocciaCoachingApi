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
    /// <param name="Since">Revisión del catálogo en que se agregó (ver <see cref="FeatureCatalog.Revision"/>).</param>
    public sealed record FeatureDefinition(
        string Key,
        string Role,
        string Group,
        string Name,
        string Description,
        bool IsCore = false,
        int Since = 1);

    /// <summary>
    /// ES: Catálogo de funcionalidades por rol. Es la única fuente de verdad: la API lo expone en
    /// <c>GET /api/v1/features/catalog</c>, el back office lo usa para armar los planes y la app
    /// para mostrar los candados.
    /// <para>
    /// Para agregar una funcionalidad nueva: súbele 1 a <see cref="Revision"/> y añádela aquí con
    /// <c>Since: Revision</c>. Aparece sola en los planes del back office marcada como "Nueva" y,
    /// mientras el administrador no guarde ese plan, queda habilitada (no se le quita nada a nadie).
    /// Al guardar el plan se aplica lo que haya marcado.
    /// </para>
    /// </summary>
    public static class FeatureCatalog
    {
        /// <summary>ES: Revisión del catálogo. Súbela cada vez que agregues funcionalidades.</summary>
        public const int Revision = 5;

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
                "Protocolo SAREMAS+ (28 lanzamientos estándar o pruebas diseñadas), calificado con animaciones por nivel."),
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

            // Revisión 2 (diciembre 2026)
            new("coach.planning.agenda", AuthRoles.Coach, GroupPlanning, "Mi calendario",
                "Agenda del entrenador: sus actividades y las sesiones programadas a los atletas.", Since: 2),
            new("coach.planning.training.rules", AuthRoles.Coach, GroupPlanning, "Reglas de entrenamiento del equipo",
                "Ubicación al iniciar, tiempos mínimos por bloque y fotos de evidencia.", Since: 2),
            new("coach.planning.theory", AuthRoles.Coach, GroupPlanning, "Entrenamiento teórico",
                "Cuestionarios del reglamento World Boccia y bloques teóricos en las sesiones.", Since: 2),
            new("coach.evaluations.saremas.design", AuthRoles.Coach, GroupEvaluations, "Diseño de pruebas SAREMAS+",
                "Pruebas SAREMAS+ propias: componentes, orden, diagonal y descripción de los niveles.", Since: 2),

            // Revisión 4 (diciembre 2026)
            new("coach.ranking", AuthRoles.Coach, GroupAnalysis, "Ranking",
                "Ranking mundial y nacional, con los puestos de sus atletas.", Since: 4),

            // Revisión 5 (diciembre 2026)
            new("coach.competitions", AuthRoles.Coach, GroupMain, "Competencias",
                "Torneos: convocatoria (con o sin cuenta), participantes, puestos y palmarés.", Since: 5),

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

            // Revisión 3 (diciembre 2026)
            new("athlete.achievements", AuthRoles.Athlete, GroupMain, "Mis logros",
                "Medallas y torneos (local, regional, nacional, internacional) con el entrenador a cargo.", Since: 3),

            // Revisión 4 (diciembre 2026)
            new("athlete.ranking", AuthRoles.Athlete, GroupAnalysis, "Ranking",
                "Ranking mundial y de su país, y el puesto en el que está.", Since: 4),

            // Revisión 5 (diciembre 2026)
            new("athlete.competitions", AuthRoles.Athlete, GroupMain, "Mis competencias",
                "Competencias a las que lo convocaron, con fechas, sede y su resultado.", Since: 5),
        ];

        private static readonly Dictionary<string, FeatureDefinition> ByKey =
            All.ToDictionary(f => f.Key, StringComparer.OrdinalIgnoreCase);

        public static FeatureDefinition? Find(string? key)
            => key is not null && ByKey.TryGetValue(key, out var feature) ? feature : null;

        public static bool Exists(string? key) => Find(key) is not null;
    }
}
