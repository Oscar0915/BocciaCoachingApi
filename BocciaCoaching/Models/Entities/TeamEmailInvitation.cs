using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: Invitación a un equipo enviada a un correo que todavía no tiene cuenta.
    /// Cuando alguien crea la cuenta con ese correo (o con el enlace del correo, que lleva
    /// <see cref="Token"/>), la invitación se convierte en una notificación de invitación normal
    /// para que la acepte o la rechace desde la app.
    /// </summary>
    [Table("TeamEmailInvitation")]
    public class TeamEmailInvitation
    {
        [Key]
        public Guid TeamEmailInvitationId { get; set; }

        public Guid TeamId { get; set; }

        /// <summary>ES: Entrenador que invitó (remitente de la notificación).</summary>
        public Guid CoachId { get; set; }

        /// <summary>ES: Correo invitado, en minúsculas y sin espacios.</summary>
        [MaxLength(150)]
        public string Email { get; set; } = string.Empty;

        /// <summary>ES: Nombre del deportista, si el entrenador lo escribió (para el saludo del correo).</summary>
        [MaxLength(100)]
        public string? Name { get; set; }

        [MaxLength(300)]
        public string? Message { get; set; }

        /// <summary>ES: Código secreto del enlace del correo (URL-safe).</summary>
        [MaxLength(64)]
        public string Token { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; }
        public DateTime ExpiresAt { get; set; }
        public DateTime LastSentAt { get; set; }
        public int SentCount { get; set; }

        /// <summary>ES: Cuándo se creó la cuenta y la invitación pasó a sus notificaciones.</summary>
        public DateTime? ClaimedAt { get; set; }
        public Guid? ClaimedUserId { get; set; }

        public DateTime? CancelledAt { get; set; }

        /// <summary>ES: Rol con que se invita: "athlete" (deportista) o "coach" (entrenador del equipo).</summary>
        [MaxLength(10)]
        public string Role { get; set; } = TeamInviteRoles.Athlete;
    }

    /// <summary>ES: Roles con que se puede invitar a un equipo.</summary>
    public static class TeamInviteRoles
    {
        public const string Athlete = "athlete";
        public const string Coach = "coach";

        public static string Normalize(string? role) =>
            string.Equals(role?.Trim(), Coach, StringComparison.OrdinalIgnoreCase) ? Coach : Athlete;
    }
}
