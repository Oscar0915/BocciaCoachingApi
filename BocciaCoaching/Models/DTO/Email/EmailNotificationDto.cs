namespace BocciaCoaching.Models.DTO.Email
{
    public class EmailNotificationDto
    {
        public string ToEmail { get; set; } = string.Empty;
        public string ToName { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string HtmlBody { get; set; } = string.Empty;
        public string PlainTextBody { get; set; } = string.Empty;
        public bool IsHtml { get; set; } = true;
    }

    public class TeamInvitationEmailDto
    {
        public string ToEmail { get; set; } = string.Empty;
        public string AthleteName { get; set; } = string.Empty;
        public string TeamName { get; set; } = string.Empty;
        public string CoachName { get; set; } = string.Empty;
        public string InvitationLink { get; set; } = string.Empty;
        /// <summary>ES: false = aún no tiene cuenta: el correo le pide crearla con este mismo correo.</summary>
        public bool HasAccount { get; set; } = true;
        /// <summary>ES: true = se invita como entrenador del equipo.</summary>
        public bool AsCoach { get; set; }
        /// <summary>ES: Mensaje personal del entrenador (opcional).</summary>
        public string? Message { get; set; }
        /// <summary>ES: Hasta cuándo vale la invitación (solo para cuentas nuevas).</summary>
        public DateTime? ExpiresAt { get; set; }
    }

    public class GeneralNotificationEmailDto
    {
        public string ToEmail { get; set; } = string.Empty;
        public string RecipientName { get; set; } = string.Empty;
        public string NotificationTitle { get; set; } = string.Empty;
        public string NotificationMessage { get; set; } = string.Empty;
        public string NotificationType { get; set; } = string.Empty;
    }
}
