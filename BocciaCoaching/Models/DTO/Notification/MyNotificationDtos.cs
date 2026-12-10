namespace BocciaCoaching.Models.DTO.Notification
{
    /// <summary>ES: Notificación de la bandeja del usuario autenticado.</summary>
    public sealed class MyNotificationDto
    {
        public Guid NotificationId { get; set; }

        /// <summary>ES: invitation | training | evaluation | feedback | planning | team | general</summary>
        public string Kind { get; set; } = "general";
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string? TypeName { get; set; }
        public Guid? ReferenceId { get; set; }

        /// <summary>ES: Pantalla de la app a la que lleva ("pantalla" o "pantalla:id").</summary>
        public string? Target { get; set; }
        public Guid SenderId { get; set; }
        public string? SenderName { get; set; }
        public string? SenderImage { get; set; }
        /// <summary>ES: El remitente tiene el perfil verificado (p. ej. un entrenador que invita).</summary>
        public bool SenderVerified { get; set; }

        /// <summary>ES: Fecha de creación en UTC.</summary>
        public DateTime? CreatedAt { get; set; }
        public bool IsRead { get; set; }
        public DateTime? ReadAt { get; set; }

        /// <summary>ES: Invitación pendiente: se puede aceptar o rechazar.</summary>
        public bool CanRespond { get; set; }
    }

    public sealed class MyNotificationsPageDto
    {
        public List<MyNotificationDto> Items { get; set; } = new();
        public int Total { get; set; }
        public int UnreadCount { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
    }

    public sealed class UnreadCountDto
    {
        public int UnreadCount { get; set; }
        /// <summary>ES: Fecha de la notificación más reciente (la app recarga la lista solo si cambia).</summary>
        public DateTime? LatestAt { get; set; }
    }
}
