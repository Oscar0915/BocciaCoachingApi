using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>ES: Preferencias de recordatorios automáticos del usuario (sesiones y bienestar).</summary>
    [Table("UserReminderSetting")]
    public class UserReminderSetting
    {
        [Key]
        public Guid UserId { get; set; }

        /// <summary>ES: Aviso una hora antes de cada sesión programada con hora.</summary>
        public bool SessionReminders { get; set; } = true;

        /// <summary>ES: Aviso diario para responder el bienestar (solo atletas con equipo).</summary>
        public bool WellnessReminders { get; set; } = true;

        /// <summary>ES: Hora local (0-23) del recordatorio de bienestar.</summary>
        public int WellnessHour { get; set; } = 7;

        public DateTime? UpdatedAt { get; set; }
    }

    /// <summary>ES: Recordatorios ya enviados, para no repetirlos.</summary>
    [Table("ReminderLog")]
    public class ReminderLog
    {
        [Key]
        public Guid ReminderLogId { get; set; } = Guid.NewGuid();

        public Guid UserId { get; set; }

        /// <summary>ES: session | wellness.</summary>
        [MaxLength(20)]
        public string Kind { get; set; } = "session";

        /// <summary>ES: Qué recordó: el id de la sesión, o la fecha local del bienestar (aaaa-MM-dd).</summary>
        [MaxLength(60)]
        public string RefKey { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
