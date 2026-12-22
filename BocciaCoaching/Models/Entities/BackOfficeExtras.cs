using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>ES: Anuncio enviado desde el back office (notificación en la app y, si se pidió, correo).</summary>
    [Table("Announcement")]
    public class Announcement
    {
        [Key]
        public Guid AnnouncementId { get; set; } = Guid.NewGuid();

        [MaxLength(150)]
        public string Title { get; set; } = string.Empty;

        [Column(TypeName = "text")]
        public string Message { get; set; } = string.Empty;

        /// <summary>ES: all | coaches | athletes | entity-admins | org.</summary>
        [MaxLength(40)]
        public string Audience { get; set; } = "all";

        /// <summary>ES: Solo cuando Audience = org: la entidad destinataria.</summary>
        public Guid? OrganizationId { get; set; }

        public bool SendEmail { get; set; }

        public Guid SentById { get; set; }

        /// <summary>ES: A cuántas personas se les creó la notificación.</summary>
        public int Recipients { get; set; }

        /// <summary>ES: Cuántos correos se enviaron bien (0 si no se pidió correo).</summary>
        public int EmailsSent { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>ES: Pago o renovación del paquete de una entidad, registrado a mano en el back office.</summary>
    [Table("OrganizationPayment")]
    public class OrganizationPayment
    {
        [Key]
        public Guid OrganizationPaymentId { get; set; } = Guid.NewGuid();

        public Guid OrganizationId { get; set; }

        public long AmountInCents { get; set; }

        [MaxLength(8)]
        public string Currency { get; set; } = "COP";

        /// <summary>ES: Cómo pagó: transferencia, consignación, convenio…</summary>
        [MaxLength(60)]
        public string? Method { get; set; }

        [MaxLength(120)]
        public string? Reference { get; set; }

        [MaxLength(500)]
        public string? Notes { get; set; }

        /// <summary>ES: Fecha del pago (la que dice el comprobante).</summary>
        public DateTime PaidAt { get; set; }

        /// <summary>ES: Vigencia del paquete antes y después de registrar el pago (si se extendió).</summary>
        public DateTime? PreviousEndsAt { get; set; }
        public DateTime? NewEndsAt { get; set; }

        public Guid RecordedById { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>
    /// ES: Registro de cada acción del equipo de soporte en el back office (qué hizo quién y cuándo).
    /// Se guarda método y ruta, nunca el contenido, para no copiar datos sensibles.
    /// </summary>
    [Table("AdminAuditLog")]
    public class AdminAuditLog
    {
        [Key]
        public Guid AdminAuditLogId { get; set; } = Guid.NewGuid();

        public Guid ActorId { get; set; }

        [MaxLength(8)]
        public string Method { get; set; } = "POST";

        [MaxLength(300)]
        public string Path { get; set; } = string.Empty;

        [MaxLength(300)]
        public string? Query { get; set; }

        public int StatusCode { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
