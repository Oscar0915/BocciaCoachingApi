using System.ComponentModel.DataAnnotations;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;

namespace BocciaCoaching.Models.DTO.BackOffice
{
    // ---------------- Solicitudes ----------------

    public class CreateTicketDto
    {
        [Required(ErrorMessage = "El asunto es requerido"), StringLength(200, MinimumLength = 5, ErrorMessage = "El asunto debe tener entre 5 y 200 caracteres")]
        public string Subject { get; set; } = string.Empty;

        [Required(ErrorMessage = "La descripción es requerida"), StringLength(4000, MinimumLength = 10, ErrorMessage = "La descripción debe tener entre 10 y 4000 caracteres")]
        public string Description { get; set; } = string.Empty;

        [Required(ErrorMessage = "La categoría es requerida (Cuenta, Suscripcion, ErrorTecnico, Evaluaciones u Otro)")]
        public TicketCategory? Category { get; set; }

        /// <summary>Baja, Media (por defecto) o Alta. "Urgente" solo la asigna el equipo de soporte.</summary>
        public TicketPriority? Priority { get; set; }

        /// <summary>Imágenes opcionales (capturas de la falla). Máx. 5, PNG/JPEG/WebP de hasta 3 MB.</summary>
        public List<TicketAttachmentUploadDto>? Attachments { get; set; }
    }

    public class TicketMessageDto
    {
        [Required(ErrorMessage = "El mensaje es requerido"), StringLength(4000, MinimumLength = 2)]
        public string Message { get; set; } = string.Empty;

        /// <summary>Imágenes opcionales para el mensaje. Máx. 5, PNG/JPEG/WebP de hasta 3 MB.</summary>
        public List<TicketAttachmentUploadDto>? Attachments { get; set; }
    }

    /// <summary>Imagen adjunta enviada como data URL (<c>data:image/png;base64,...</c>) o base64 puro.</summary>
    public class TicketAttachmentUploadDto
    {
        [MaxLength(200)]
        public string? FileName { get; set; }

        [Required(ErrorMessage = "La imagen adjunta está vacía")]
        public string DataUrl { get; set; } = string.Empty;
    }

    public class TicketStaffReplyDto : TicketMessageDto
    {
        /// <summary>true = nota interna (el usuario no la ve ni recibe correo).</summary>
        public bool IsInternal { get; set; }

        /// <summary>Opcional: cambia el estado en el mismo paso (p. ej. EsperandoUsuario o Resuelto).</summary>
        public TicketStatus? Status { get; set; }
    }

    public class TicketChangeStatusDto
    {
        [Required(ErrorMessage = "El estado es requerido")]
        public TicketStatus? Status { get; set; }

        [MaxLength(4000)]
        public string? Message { get; set; }
    }

    public class TicketChangePriorityDto
    {
        [Required(ErrorMessage = "La prioridad es requerida")]
        public TicketPriority? Priority { get; set; }
    }

    // ---------------- Filtros ----------------

    public class MyTicketsQuery : PageQuery
    {
        public TicketStatus? Status { get; set; }
    }

    public class TicketQuery : PageQuery
    {
        public TicketStatus? Status { get; set; }
        public TicketPriority? Priority { get; set; }
        public TicketCategory? Category { get; set; }

        /// <summary>Busca en número, asunto y nombre/email del solicitante.</summary>
        public string? Search { get; set; }

        public Guid? AssignedToId { get; set; }
        public bool? Unassigned { get; set; }

        /// <summary>true = solo abiertos con el SLA vencido.</summary>
        public bool? Overdue { get; set; }

        /// <summary>true = solo abiertos (Abierto, EnProgreso, EsperandoUsuario).</summary>
        public bool? OpenOnly { get; set; }
    }

    // ---------------- Respuestas ----------------

    public class TicketListItemDto
    {
        public Guid TicketId { get; set; }
        public string TicketNumber { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public TicketCategory Category { get; set; }
        public TicketPriority Priority { get; set; }
        public TicketStatus Status { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        /// <summary>Fecha y hora objetivo de resolución (UTC) según la prioridad.</summary>
        public DateTime DueAt { get; set; }

        /// <summary>Abierto y con el SLA vencido.</summary>
        public bool IsOverdue { get; set; }

        public DateTime? FirstResponseAt { get; set; }
        public string? RequesterName { get; set; }
        public Guid? AssignedToId { get; set; }
        public string? AssignedToName { get; set; }
    }

    public class TicketDetailDto : TicketListItemDto
    {
        public string Description { get; set; } = string.Empty;
        public Guid RequesterId { get; set; }
        public string? RequesterEmail { get; set; }
        public DateTime? ResolvedAt { get; set; }
        public DateTime? ClosedAt { get; set; }
        public List<TicketMessageItemDto> Messages { get; set; } = new();

        /// <summary>Todas las imágenes del ticket. <c>TicketMessageId</c> null = adjuntas al crearlo.</summary>
        public List<TicketAttachmentDto> Attachments { get; set; } = new();
    }

    public class TicketAttachmentDto
    {
        public Guid AttachmentId { get; set; }
        public Guid? TicketMessageId { get; set; }
        public string FileName { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;
        public long SizeBytes { get; set; }
        public bool FromRequester { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class TicketMessageItemDto
    {
        public Guid TicketMessageId { get; set; }
        public string Body { get; set; } = string.Empty;
        public bool IsInternal { get; set; }

        /// <summary>Mensaje automático (cambios de estado, prioridad o asignación).</summary>
        public bool IsSystem { get; set; }

        public bool IsFromRequester { get; set; }
        public string? AuthorName { get; set; }
        public DateTime CreatedAt { get; set; }

        /// <summary>Ids de las imágenes adjuntas a este mensaje (detalle en <c>TicketDetailDto.Attachments</c>).</summary>
        public List<Guid> AttachmentIds { get; set; } = new();
    }
}
