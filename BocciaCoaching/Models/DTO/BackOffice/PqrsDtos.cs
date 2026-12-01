using System.ComponentModel.DataAnnotations;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.Entities;

namespace BocciaCoaching.Models.DTO.BackOffice
{
    // ---------------- Solicitudes ----------------

    public class CreatePqrsDto
    {
        [Required(ErrorMessage = "El tipo es requerido (Peticion, Queja, Reclamo o Sugerencia)")]
        public PqrsType? Type { get; set; }

        [Required(ErrorMessage = "El asunto es requerido"), StringLength(200, MinimumLength = 5, ErrorMessage = "El asunto debe tener entre 5 y 200 caracteres")]
        public string Subject { get; set; } = string.Empty;

        [Required(ErrorMessage = "La descripción es requerida"), StringLength(4000, MinimumLength = 10, ErrorMessage = "La descripción debe tener entre 10 y 4000 caracteres")]
        public string Description { get; set; } = string.Empty;
    }

    public class PqrsMessageDto
    {
        [Required(ErrorMessage = "El mensaje es requerido"), StringLength(4000, MinimumLength = 2)]
        public string Message { get; set; } = string.Empty;
    }

    public class PqrsStaffCommentDto : PqrsMessageDto
    {
        /// <summary>true = nota interna (el solicitante no la ve); false = comentario visible para el solicitante.</summary>
        public bool IsInternal { get; set; } = true;
    }

    public class PqrsRespondDto
    {
        [Required(ErrorMessage = "La respuesta es requerida"), StringLength(4000, MinimumLength = 10, ErrorMessage = "La respuesta debe tener entre 10 y 4000 caracteres")]
        public string Response { get; set; } = string.Empty;
    }

    public class PqrsChangeStatusDto
    {
        [Required(ErrorMessage = "El estado es requerido")]
        public PqrsStatus? Status { get; set; }

        [MaxLength(4000)]
        public string? Message { get; set; }
    }

    /// <summary>ES: Asignación a un usuario con rol Admin o Support. <c>null</c> quita la asignación.</summary>
    public class AssignCaseDto
    {
        public Guid? AssignedToId { get; set; }
    }

    // ---------------- Filtros ----------------

    public class MyPqrsQuery : PageQuery
    {
        public PqrsStatus? Status { get; set; }
    }

    public class PqrsQuery : PageQuery
    {
        public PqrsStatus? Status { get; set; }
        public PqrsType? Type { get; set; }

        /// <summary>Busca en radicado, asunto y nombre/email del solicitante.</summary>
        public string? Search { get; set; }

        public Guid? AssignedToId { get; set; }

        /// <summary>true = solo sin asignar.</summary>
        public bool? Unassigned { get; set; }

        /// <summary>true = solo abiertas con el plazo vencido.</summary>
        public bool? Overdue { get; set; }

        /// <summary>true = solo abiertas (Radicada o EnTramite).</summary>
        public bool? OpenOnly { get; set; }
    }

    // ---------------- Respuestas ----------------

    public class PqrsListItemDto
    {
        public Guid PqrsId { get; set; }
        public string FilingNumber { get; set; } = string.Empty;
        public PqrsType Type { get; set; }
        public PqrsStatus Status { get; set; }
        public string Subject { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }

        /// <summary>Fecha límite de respuesta (fecha local de Colombia).</summary>
        public DateOnly DueDate { get; set; }

        /// <summary>Abierta y con el plazo vencido.</summary>
        public bool IsOverdue { get; set; }

        /// <summary>Días hábiles que faltan (negativo si está vencida). null si ya fue respondida o cerrada.</summary>
        public int? BusinessDaysRemaining { get; set; }

        public string? RequesterName { get; set; }
        public Guid? AssignedToId { get; set; }
        public string? AssignedToName { get; set; }
        public DateTime? RespondedAt { get; set; }
    }

    public class PqrsDetailDto : PqrsListItemDto
    {
        public string Description { get; set; } = string.Empty;
        public Guid RequesterId { get; set; }
        public string? RequesterEmail { get; set; }
        public string? Response { get; set; }
        public DateTime? ClosedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public List<PqrsEventDto> Events { get; set; } = new();
    }

    public class PqrsEventDto
    {
        public Guid PqrsEventId { get; set; }
        public PqrsEventType Type { get; set; }
        public PqrsStatus? FromStatus { get; set; }
        public PqrsStatus? ToStatus { get; set; }
        public string? Message { get; set; }
        public bool IsInternal { get; set; }

        /// <summary>true si lo escribió el propio solicitante.</summary>
        public bool IsFromRequester { get; set; }

        public string? AuthorName { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
