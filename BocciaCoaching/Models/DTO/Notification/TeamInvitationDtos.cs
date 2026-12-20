using System.ComponentModel.DataAnnotations;

namespace BocciaCoaching.Models.DTO.Notification
{
    /// <summary>ES: Invitar a un deportista a un equipo por correo (tenga o no cuenta).</summary>
    public sealed class InviteToTeamDto
    {
        [Required(ErrorMessage = "Escribe el correo del deportista.")]
        [EmailAddress(ErrorMessage = "El correo no es válido.")]
        [MaxLength(150)]
        public string Email { get; set; } = string.Empty;

        /// <summary>ES: Nombre del deportista (opcional): personaliza el correo si aún no tiene cuenta.</summary>
        [MaxLength(100)]
        public string? Name { get; set; }

        [MaxLength(300)]
        public string? Message { get; set; }

        /// <summary>ES: "athlete" (por defecto) o "coach" (entrenador del equipo; solo lo invita el responsable).</summary>
        [MaxLength(10)]
        public string? Role { get; set; }
    }

    /// <summary>ES: Resultado de invitar o reenviar.</summary>
    public sealed class TeamInvitationResultDto
    {
        /// <summary>ES: "sent" (tiene cuenta: la ve en sus notificaciones) o "pending-account" (se le envió un correo para crearla).</summary>
        public string Status { get; set; } = "sent";
        public bool HasAccount { get; set; }
        public string Email { get; set; } = string.Empty;
        public string? AthleteName { get; set; }
        public Guid InvitationId { get; set; }
        /// <summary>ES: false si no se pudo enviar el correo o si ya se había enviado hace un momento.</summary>
        public bool EmailSent { get; set; }
    }

    /// <summary>ES: Invitación de un equipo que aún no se responde.</summary>
    public sealed class TeamPendingInvitationDto
    {
        /// <summary>ES: Id de la invitación por correo o de la notificación (si ya tiene cuenta).</summary>
        public Guid InvitationId { get; set; }
        public string Email { get; set; } = string.Empty;
        public string? Name { get; set; }
        /// <summary>ES: true = ya tiene cuenta y la invitación está en sus notificaciones.</summary>
        public bool HasAccount { get; set; }
        public DateTime SentAt { get; set; }
        public DateTime? ExpiresAt { get; set; }
        public bool Expired { get; set; }
        public int SentCount { get; set; }
        /// <summary>ES: "athlete" o "coach".</summary>
        public string Role { get; set; } = "athlete";
    }

    /// <summary>ES: Datos públicos del enlace del correo (para preparar el registro).</summary>
    public sealed class PublicTeamInvitationDto
    {
        public string Email { get; set; } = string.Empty;
        public string? Name { get; set; }
        public string TeamName { get; set; } = string.Empty;
        public string CoachName { get; set; } = string.Empty;
        /// <summary>ES: "pending", "claimed", "cancelled" o "expired".</summary>
        public string Status { get; set; } = "pending";
        /// <summary>ES: "athlete" o "coach" (crear la cuenta como entrenador).</summary>
        public string Role { get; set; } = "athlete";
    }
}
