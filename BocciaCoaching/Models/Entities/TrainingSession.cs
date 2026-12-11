using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    [Table("TrainingSession")]
    public class TrainingSession
    {
        [Key]
        public Guid TrainingSessionId { get; set; }

        /// <summary>Relación con el microciclo</summary>
        public Guid MicrocycleId { get; set; }

        [ForeignKey("MicrocycleId")]
        public Microcycle? Microcycle { get; set; }

        /// <summary>Día de la semana: lunes, martes, miercoles, jueves, viernes, sabado, domingo</summary>
        public string DayOfWeek { get; set; } = string.Empty;

        /// <summary>Duración en minutos</summary>
        public int Duration { get; set; }

        /// <summary>programada, en_proceso, terminada, finalizada, cancelada</summary>
        public string Status { get; set; } = "programada";

        public DateTime? StartTime { get; set; }
        public DateTime? EndTime { get; set; }

        /// <summary>Ruta relativa de la evidencia fotográfica 1</summary>
        public string? PhotoEvidence1 { get; set; }

        /// <summary>Ruta relativa de la evidencia fotográfica 2</summary>
        public string? PhotoEvidence2 { get; set; }

        /// <summary>Ruta relativa de la evidencia fotográfica 3</summary>
        public string? PhotoEvidence3 { get; set; }

        /// <summary>Ruta relativa de la evidencia fotográfica 4</summary>
        public string? PhotoEvidence4 { get; set; }

        // ── Ubicación al iniciar (si el equipo la exige) ──
        public double? StartLatitude { get; set; }
        public double? StartLongitude { get; set; }

        /// <summary>ES: Distancia (m) al escenario del equipo al iniciar.</summary>
        public double? StartDistanceMeters { get; set; }

        // ── Retroalimentación del atleta ──
        /// <summary>ES: Fatiga percibida al iniciar la sesión (RPE de fatiga, 0-10).</summary>
        public int? StartFatigueRpe { get; set; }

        /// <summary>ES: Número de la sesión en la semana (Día 1, Día 2…). Si se pierde un día, la
        /// sesión pasa a otro día pero conserva su número (y su carga).</summary>
        public int? Sequence { get; set; }

        /// <summary>ES: Bienestar al iniciar (1-5: sueño, ánimo) y fatiga y bienestar al terminar.</summary>
        public int? StartWellbeing { get; set; }
        public int? EndFatigueRpe { get; set; }
        public int? EndWellbeing { get; set; }

        /// <summary>ES: Lo mismo según el auxiliar (BC3), registrado aparte del atleta.</summary>
        public int? AssistantStartFatigue { get; set; }
        public int? AssistantStartWellbeing { get; set; }
        public int? AssistantEndFatigue { get; set; }
        public int? AssistantEndWellbeing { get; set; }

        /// <summary>ES: Pausas: inicio de la pausa actual (null si no está en pausa) y segundos en pausa ya cerrados.</summary>
        public DateTime? PausedAt { get; set; }
        public int PausedSeconds { get; set; }

        /// <summary>ES: Esfuerzo percibido (RPE) 1-10.</summary>
        public int? AthleteRpe { get; set; }

        // ── Intensidad esperada por el entrenador ──
        /// <summary>
        /// ES: Intensidad que el entrenador espera de la sesión (RPE CR-10, 0-10), fijada al programarla y
        /// antes de que el atleta la inicie. Se cruza con el RPE del atleta para calibrar la percepción.
        /// </summary>
        public int? PlannedRpe { get; set; }
        public DateTime? PlannedRpeAt { get; set; }

        /// <summary>ES: Entrenador que inició la sesión desde su dispositivo (atleta sin dispositivo).</summary>
        public Guid? StartedByCoachId { get; set; }

        /// <summary>
        /// ES: Hora programada ("HH:mm", opcional). Un atleta puede tener varias sesiones el mismo día:
        /// se ordenan por esta hora y luego por la fecha de creación.
        /// </summary>
        [System.ComponentModel.DataAnnotations.MaxLength(5)]
        public string? ScheduledTime { get; set; }

        /// <summary>ES: Cómo se sintió: 1 (mal) a 5 (excelente).</summary>
        public int? AthleteSatisfaction { get; set; }

        [Column(TypeName = "text")]
        public string? AthleteFeedback { get; set; }
        public DateTime? FeedbackAt { get; set; }

        /// <summary>
        /// Porcentaje de lanzamientos de la sesión (ej: 25 = 25%).
        /// Si el 100% = TotalThrowsBase, entonces el máximo de lanzamientos = TotalThrowsBase * ThrowPercentage / 100
        /// </summary>
        public double ThrowPercentage { get; set; }

        /// <summary>Base total de lanzamientos que representa el 100% (ej: 1000)</summary>
        public int TotalThrowsBase { get; set; } = 1000;

        /// <summary>Máximo de lanzamientos calculado = TotalThrowsBase * ThrowPercentage / 100</summary>
        [NotMapped]
        public int MaxThrows => (int)(TotalThrowsBase * ThrowPercentage / 100);

        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? UpdatedAt { get; set; }

        /// <summary>Partes de la sesión (Propulsion, Saremas, 2x1, Escenarios de juego)</summary>
        public ICollection<SessionPart> Parts { get; set; } = new List<SessionPart>();
    }
}

