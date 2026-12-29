using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: Imagen adjunta a un ticket de soporte (captura de pantalla de la falla, etc.).
    /// Si <see cref="TicketMessageId"/> es null, se adjuntó al crear el ticket; si no, pertenece
    /// a ese mensaje de la conversación. Se guarda en base64 (sin el prefijo data:).
    /// La tabla la crea <c>StatisticsMaintenanceService</c> si no existe
    /// (ver también <c>create_ticket_attachments.sql</c>).
    /// </summary>
    [Table("TicketAttachment")]
    public class TicketAttachment
    {
        [Key]
        public Guid AttachmentId { get; set; }

        public Guid TicketId { get; set; }

        public Guid? TicketMessageId { get; set; }

        [Required, MaxLength(200)]
        public string FileName { get; set; } = string.Empty;

        /// <summary>image/png, image/jpeg o image/webp.</summary>
        [Required, MaxLength(50)]
        public string ContentType { get; set; } = "image/png";

        public long SizeBytes { get; set; }

        [Required]
        public string DataBase64 { get; set; } = string.Empty;

        /// <summary>ES: Ruta en S3; null si el contenido está en la base de datos.</summary>
        [MaxLength(200)]
        public string? StorageKey { get; set; }

        public Guid? UploadedById { get; set; }

        public DateTime CreatedAt { get; set; }
    }
}
