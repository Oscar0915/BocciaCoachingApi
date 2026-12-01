using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace BocciaCoaching.Models.Entities
{
    // ======================= PQRS =======================

    /// <summary>ES: Tipo de PQRS.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter<PqrsType>))]
    public enum PqrsType
    {
        Peticion,
        Queja,
        Reclamo,
        Sugerencia
    }

    /// <summary>
    /// ES: Estado de una PQRS. Flujo: Radicada → EnTramite → Respondida → Cerrada.
    /// Una respondida puede reabrirse (vuelve a EnTramite) si el solicitante no queda conforme.
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter<PqrsStatus>))]
    public enum PqrsStatus
    {
        Radicada,
        EnTramite,
        Respondida,
        Cerrada
    }

    /// <summary>
    /// ES: Petición, queja, reclamo o sugerencia radicada por un usuario. Tiene número de radicado
    /// consecutivo y fecha de vencimiento en días hábiles de Colombia.
    /// </summary>
    [Table("Pqrs")]
    public class Pqrs
    {
        [Key]
        public Guid PqrsId { get; set; }

        /// <summary>ES: Número de radicado, p. ej. PQRS-2026-000123.</summary>
        [Required, MaxLength(20)]
        public string FilingNumber { get; set; } = string.Empty;

        public PqrsType Type { get; set; }
        public PqrsStatus Status { get; set; } = PqrsStatus.Radicada;

        [Required, MaxLength(200)]
        public string Subject { get; set; } = string.Empty;

        [Required, MaxLength(4000)]
        public string Description { get; set; } = string.Empty;

        public Guid RequesterId { get; set; }
        public User? Requester { get; set; }

        /// <summary>ES: Usuario de soporte o admin responsable.</summary>
        public Guid? AssignedToId { get; set; }
        public User? AssignedTo { get; set; }

        /// <summary>ES: Día límite de respuesta (fecha local de Colombia, días hábiles).</summary>
        public DateTime DueDate { get; set; }

        /// <summary>ES: Respuesta formal al solicitante.</summary>
        [MaxLength(4000)]
        public string? Response { get; set; }

        public Guid? RespondedById { get; set; }
        public DateTime? RespondedAt { get; set; }
        public DateTime? ClosedAt { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        public ICollection<PqrsEvent>? Events { get; set; }
    }

    [JsonConverter(typeof(JsonStringEnumConverter<PqrsEventType>))]
    public enum PqrsEventType
    {
        Created,
        StatusChanged,
        Assigned,
        Responded,
        Comment,
        InternalNote,
        Reopened
    }

    /// <summary>ES: Historial y comentarios de una PQRS. Las notas internas no las ve el solicitante.</summary>
    [Table("PqrsEvent")]
    public class PqrsEvent
    {
        [Key]
        public Guid PqrsEventId { get; set; }

        public Guid PqrsId { get; set; }
        public Pqrs? Pqrs { get; set; }

        public PqrsEventType Type { get; set; }
        public PqrsStatus? FromStatus { get; set; }
        public PqrsStatus? ToStatus { get; set; }

        [MaxLength(4000)]
        public string? Message { get; set; }

        public bool IsInternal { get; set; }

        public Guid? AuthorId { get; set; }
        public User? Author { get; set; }

        public DateTime CreatedAt { get; set; }
    }

    // ======================= TICKETS =======================

    [JsonConverter(typeof(JsonStringEnumConverter<TicketCategory>))]
    public enum TicketCategory
    {
        Cuenta,
        Suscripcion,
        ErrorTecnico,
        Evaluaciones,
        Otro
    }

    [JsonConverter(typeof(JsonStringEnumConverter<TicketPriority>))]
    public enum TicketPriority
    {
        Baja,
        Media,
        Alta,
        Urgente
    }

    /// <summary>
    /// ES: Estado de un ticket. Flujo habitual: Abierto → EnProgreso ⇄ EsperandoUsuario → Resuelto → Cerrado.
    /// Un resuelto puede reabrirse.
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter<TicketStatus>))]
    public enum TicketStatus
    {
        Abierto,
        EnProgreso,
        EsperandoUsuario,
        Resuelto,
        Cerrado
    }

    /// <summary>ES: Ticket de soporte técnico, con prioridad y tiempo objetivo de resolución (SLA).</summary>
    [Table("SupportTicket")]
    public class SupportTicket
    {
        [Key]
        public Guid TicketId { get; set; }

        /// <summary>ES: Número consecutivo, p. ej. TCK-2026-000045.</summary>
        [Required, MaxLength(20)]
        public string TicketNumber { get; set; } = string.Empty;

        [Required, MaxLength(200)]
        public string Subject { get; set; } = string.Empty;

        [Required, MaxLength(4000)]
        public string Description { get; set; } = string.Empty;

        public TicketCategory Category { get; set; }
        public TicketPriority Priority { get; set; } = TicketPriority.Media;
        public TicketStatus Status { get; set; } = TicketStatus.Abierto;

        public Guid RequesterId { get; set; }
        public User? Requester { get; set; }

        public Guid? AssignedToId { get; set; }
        public User? AssignedTo { get; set; }

        /// <summary>ES: Fecha objetivo de resolución según la prioridad (UTC).</summary>
        public DateTime DueAt { get; set; }

        /// <summary>ES: Primera respuesta pública del equipo de soporte (UTC).</summary>
        public DateTime? FirstResponseAt { get; set; }

        public DateTime? ResolvedAt { get; set; }
        public DateTime? ClosedAt { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        public ICollection<TicketMessage>? Messages { get; set; }
    }

    /// <summary>ES: Mensaje de la conversación de un ticket. Las notas internas solo las ve soporte.</summary>
    [Table("TicketMessage")]
    public class TicketMessage
    {
        [Key]
        public Guid TicketMessageId { get; set; }

        public Guid TicketId { get; set; }
        public SupportTicket? Ticket { get; set; }

        public Guid? AuthorId { get; set; }
        public User? Author { get; set; }

        [Required, MaxLength(4000)]
        public string Body { get; set; } = string.Empty;

        public bool IsInternal { get; set; }

        /// <summary>ES: true si lo generó el sistema (cambio de estado, asignación…).</summary>
        public bool IsSystem { get; set; }

        public DateTime CreatedAt { get; set; }
    }

    // ======================= CONSECUTIVOS =======================

    /// <summary>ES: Contador por prefijo y año para radicados (PQRS-2026-000001) y tickets (TCK-2026-000001).</summary>
    [Table("CaseSequence")]
    public class CaseSequence
    {
        [Required, MaxLength(10)]
        public string Prefix { get; set; } = string.Empty;

        public int Year { get; set; }

        public int LastValue { get; set; }
    }
}
