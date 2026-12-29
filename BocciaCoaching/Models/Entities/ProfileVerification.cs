using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: Solicitud de verificación de perfil: el usuario demuestra que es quien dice ser
    /// (documento + selfie) y su rol deportivo (clasificación, certificado o aval de su entrenador).
    /// La revisa una persona en el back office. Al decidir se borran los archivos y queda el resultado.
    /// </summary>
    [Table("ProfileVerification")]
    public class ProfileVerification
    {
        [Key]
        public Guid ProfileVerificationId { get; set; }

        public Guid UserId { get; set; }

        /// <summary>ES: atleta | entrenador.</summary>
        [MaxLength(12)]
        public string Role { get; set; } = "atleta";

        /// <summary>ES: pending | approved | rejected | more_info | cancelled.</summary>
        [MaxLength(12)]
        public string Status { get; set; } = "pending";

        [MaxLength(120)]
        public string FullName { get; set; } = string.Empty;

        public DateTime? BirthDate { get; set; }

        /// <summary>ES: CC, TI, CE, PA...</summary>
        [MaxLength(20)]
        public string DocumentType { get; set; } = "CC";

        /// <summary>ES: Solo los últimos dígitos del documento (nunca el número completo).</summary>
        [MaxLength(8)]
        public string DocumentLast4 { get; set; } = string.Empty;

        [MaxLength(10)]
        public string? Category { get; set; }

        /// <summary>ES: Club o liga declarada.</summary>
        [MaxLength(120)]
        public string? Club { get; set; }

        /// <summary>ES: clasificacion | certificado_club | aval_entrenador | certificado_liga | titulo | carta_club.</summary>
        [MaxLength(30)]
        public string ProofKind { get; set; } = string.Empty;

        /// <summary>ES: Entrenador verificado al que se le pidió el aval.</summary>
        public Guid? EndorserCoachId { get; set; }

        /// <summary>ES: pending | accepted | declined.</summary>
        [MaxLength(10)]
        public string? EndorsementStatus { get; set; }

        public DateTime? EndorsedAt { get; set; }

        /// <summary>ES: Autorizó el tratamiento de sus datos (Ley 1581 de 2012).</summary>
        public DateTime ConsentAt { get; set; }

        public DateTime SubmittedAt { get; set; }
        public DateTime? ReviewedAt { get; set; }
        public Guid? ReviewerId { get; set; }

        [MaxLength(500)]
        public string? ReviewNote { get; set; }

        /// <summary>ES: Comprobaciones marcadas por quien revisó (JSON con una lista de textos).</summary>
        public string? ChecksJson { get; set; }
    }

    /// <summary>ES: Archivo de una solicitud (documento, selfie o soporte del rol). Se borra al decidir.</summary>
    [Table("ProfileVerificationFile")]
    public class ProfileVerificationFile
    {
        [Key]
        public Guid ProfileVerificationFileId { get; set; }

        public Guid ProfileVerificationId { get; set; }

        /// <summary>ES: doc_front | doc_back | selfie | proof.</summary>
        [MaxLength(12)]
        public string Kind { get; set; } = string.Empty;

        [MaxLength(60)]
        public string ContentType { get; set; } = "image/jpeg";

        public int SizeBytes { get; set; }

        /// <summary>ES: Contenido en base64 (sin el prefijo data:).</summary>
        public string Data { get; set; } = string.Empty;

        /// <summary>ES: Ruta en S3; null si el contenido está en la base de datos.</summary>
        [MaxLength(200)]
        public string? StorageKey { get; set; }

        public DateTime CreatedAt { get; set; }
    }
}
