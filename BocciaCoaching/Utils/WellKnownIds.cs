namespace BocciaCoaching.Utils
{
    /// <summary>
    /// ES: Identificadores fijos (GUID) para filas sembradas conocidas.
    /// EN: Well-known seeded row GUIDs.
    /// </summary>
    public static class WellKnownIds
    {
        /// <summary>Módulo de error general (antes ModuleErrorId = 1).</summary>
        public static readonly Guid GeneralModule = new("00000000-0000-0000-0000-0000000000A1");

        /// <summary>Tipo de notificación general (antes NotificationTypeId = 1).</summary>
        public static readonly Guid NotificationTypeGeneral = new("00000000-0000-0000-0000-0000000000B1");

        /// <summary>Tipo de notificación: invitación a equipo (antes NotificationTypeId = 2).</summary>
        public static readonly Guid NotificationTypeTeamInvitation = new("00000000-0000-0000-0000-0000000000B2");

        /// <summary>Tipo de notificación: sesiones de entrenamiento (programadas, canceladas, terminadas).</summary>
        public static readonly Guid NotificationTypeTraining = new("00000000-0000-0000-0000-0000000000B3");

        /// <summary>Tipo de notificación: evaluaciones.</summary>
        public static readonly Guid NotificationTypeEvaluation = new("00000000-0000-0000-0000-0000000000B4");

        /// <summary>Tipo de notificación: retroalimentación del atleta al terminar una sesión.</summary>
        public static readonly Guid NotificationTypeFeedback = new("00000000-0000-0000-0000-0000000000B5");

        /// <summary>Tipo de notificación: planificación (macrociclos y microciclos).</summary>
        public static readonly Guid NotificationTypePlanning = new("00000000-0000-0000-0000-0000000000B6");

        /// <summary>Tipo de notificación: equipo (respuestas a invitaciones, cambios del equipo).</summary>
        public static readonly Guid NotificationTypeTeam = new("00000000-0000-0000-0000-0000000000B7");
    }
}


