using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: Firma del usuario (entrenador) para los informes en PDF. Se guarda como imagen PNG
    /// o JPEG en base64. La tabla la crea <c>StatisticsMaintenanceService</c> si no existe.
    /// </summary>
    [Table("UserSignature")]
    public class UserSignature
    {
        [Key]
        public Guid UserId { get; set; }

        /// <summary>image/png o image/jpeg.</summary>
        [MaxLength(20)]
        public string ContentType { get; set; } = "image/png";

        /// <summary>Imagen en base64 (sin el prefijo data:).</summary>
        public string ImageBase64 { get; set; } = string.Empty;

        /// <summary>ES: Ruta en S3; null si el contenido está en la base de datos.</summary>
        [MaxLength(200)]
        public string? StorageKey { get; set; }

        public DateTime UpdatedAt { get; set; }
    }
}
