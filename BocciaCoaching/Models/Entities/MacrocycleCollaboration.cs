using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: Solicitud de cambio al macro de un atleta. La envía un entrenador que no lo edita; quien lo
    /// edita la acepta (y se aplica sola cuando se puede) o la rechaza con un motivo.
    /// </summary>
    [Table("MacrocycleChangeRequest")]
    public class MacrocycleChangeRequest
    {
        [Key]
        public Guid MacrocycleChangeRequestId { get; set; }

        public Guid MacrocycleId { get; set; }

        public Guid RequesterId { get; set; }

        /// <summary>ES: week | meso | event | general.</summary>
        [MaxLength(12)]
        public string TargetKind { get; set; } = "general";

        /// <summary>ES: Microciclo o mesociclo al que se refiere (null: general o evento nuevo).</summary>
        public Guid? TargetId { get; set; }

        /// <summary>ES: "Semana 14 · 7–13 abr".</summary>
        [MaxLength(120)]
        public string TargetLabel { get; set; } = string.Empty;

        /// <summary>ES: week | load | micro_type | event_add | other.</summary>
        [MaxLength(20)]
        public string Field { get; set; } = "other";

        [MaxLength(200)]
        public string? CurrentValue { get; set; }

        [MaxLength(200)]
        public string ProposedValue { get; set; } = string.Empty;

        /// <summary>ES: Carga propuesta (0-1) cuando Field = load.</summary>
        public double? ProposedLoad { get; set; }

        /// <summary>ES: Tipo de microciclo propuesto cuando Field = micro_type.</summary>
        public Guid? ProposedMicroTypeId { get; set; }

        /// <summary>
        /// ES: Cambio propuesto en JSON: UpdateMicrocycleDto (Field = week: tipo, pico y distribución de la
        /// semana) o AddMacrocycleEventDto (Field = event_add).
        /// </summary>
        public string? PayloadJson { get; set; }

        [MaxLength(1000)]
        public string Reason { get; set; } = string.Empty;

        /// <summary>ES: pending | accepted | rejected | cancelled.</summary>
        [MaxLength(12)]
        public string Status { get; set; } = "pending";

        public Guid? DecidedById { get; set; }
        public DateTime? DecidedAt { get; set; }

        [MaxLength(500)]
        public string? DecisionNote { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    /// <summary>ES: Mensaje del chat del macro (general o de una solicitud de cambio).</summary>
    [Table("MacrocycleComment")]
    public class MacrocycleComment
    {
        [Key]
        public Guid MacrocycleCommentId { get; set; }

        public Guid MacrocycleId { get; set; }

        /// <summary>ES: Solicitud a la que responde (null: conversación general del macro).</summary>
        public Guid? ChangeRequestId { get; set; }

        public Guid AuthorId { get; set; }

        [MaxLength(2000)]
        public string Text { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; }
    }

    /// <summary>ES: Nivel del equipo.</summary>
    public static class TeamLevels
    {
        public const string Club = "club";
        public const string Liga = "liga";
        public const string Regional = "regional";
        public const string Federacion = "federacion";

        public static string Normalize(string? v) => (v ?? "").Trim().ToLowerInvariant() switch
        {
            "liga" => Liga,
            "regional" or "region" => Regional,
            "federacion" or "federación" or "nacional" => Federacion,
            _ => Club,
        };

        public static string Label(string? v) => Normalize(v) switch
        {
            Liga => "Liga",
            Regional => "Regional",
            Federacion => "Federación nacional",
            _ => "Club local",
        };
    }
}
