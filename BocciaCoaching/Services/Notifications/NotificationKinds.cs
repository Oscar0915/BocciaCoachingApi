using BocciaCoaching.Utils;

namespace BocciaCoaching.Services.Notifications
{
    /// <summary>
    /// ES: Categorías de notificación que entiende la app (ícono, color y filtro) y su tipo
    /// (<see cref="Models.Entities.NotificationType"/>) en la base de datos.
    /// </summary>
    public static class NotificationKinds
    {
        public const string Invitation = "invitation";
        public const string Training = "training";
        public const string Evaluation = "evaluation";
        public const string Feedback = "feedback";
        public const string Planning = "planning";
        public const string Team = "team";
        public const string General = "general";

        public static readonly string[] All = { Invitation, Training, Evaluation, Feedback, Planning, Team, General };

        /// <summary>ES: Tipo de notificación (fila sembrada) para cada categoría.</summary>
        public static Guid TypeId(string kind) => kind switch
        {
            Invitation => WellKnownIds.NotificationTypeTeamInvitation,
            Training => WellKnownIds.NotificationTypeTraining,
            Evaluation => WellKnownIds.NotificationTypeEvaluation,
            Feedback => WellKnownIds.NotificationTypeFeedback,
            Planning => WellKnownIds.NotificationTypePlanning,
            Team => WellKnownIds.NotificationTypeTeam,
            _ => WellKnownIds.NotificationTypeGeneral,
        };

        /// <summary>
        /// ES: Categoría de una notificación antigua o creada con el tipo general: se deduce del
        /// tipo y, si es general, del texto del mensaje.
        /// </summary>
        public static string FromType(Guid typeId, string? message)
        {
            if (typeId == WellKnownIds.NotificationTypeTeamInvitation) return Invitation;
            if (typeId == WellKnownIds.NotificationTypeTraining) return Training;
            if (typeId == WellKnownIds.NotificationTypeEvaluation) return Evaluation;
            if (typeId == WellKnownIds.NotificationTypeFeedback) return Feedback;
            if (typeId == WellKnownIds.NotificationTypePlanning) return Planning;
            if (typeId == WellKnownIds.NotificationTypeTeam) return Team;

            var m = (message ?? string.Empty).ToLowerInvariant();
            if (m.Contains("evaluación") || m.Contains("evaluacion") || m.Contains("prueba")) return Evaluation;
            if (m.Contains("sesión") || m.Contains("sesion") || m.Contains("entrenamiento")) return Training;
            if (m.Contains("macrociclo") || m.Contains("microciclo")) return Planning;
            if (m.Contains("equipo")) return Team;
            return General;
        }

        /// <summary>ES: Título por defecto cuando la notificación no trae uno.</summary>
        public static string DefaultTitle(string kind) => kind switch
        {
            Invitation => "Invitación a un equipo",
            Training => "Entrenamiento",
            Evaluation => "Evaluación",
            Feedback => "Sesión terminada",
            Planning => "Planificación",
            Team => "Tu equipo",
            _ => "Boccia Coaching",
        };
    }
}
