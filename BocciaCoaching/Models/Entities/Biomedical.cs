using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: Decisión del atleta sobre un profesional del equipo biomédico de su entidad: si lo autoriza a ver
    /// su bienestar y a llevar su historia clínica. Sin fila = pendiente (aún no decide).
    /// </summary>
    [Table("BiomedConsent")]
    public class BiomedConsent
    {
        [Key]
        public Guid BiomedConsentId { get; set; }

        public Guid OrganizationId { get; set; }

        public Guid AthleteId { get; set; }

        /// <summary>ES: Usuario del profesional.</summary>
        public Guid ProfessionalId { get; set; }

        /// <summary>ES: granted | declined | revoked.</summary>
        [MaxLength(10)]
        public string Status { get; set; } = "granted";

        public DateTime DecidedAt { get; set; }

        public DateTime CreatedAt { get; set; }
    }

    /// <summary>
    /// ES: Problema de salud del atleta (lesión o enfermedad), registrado con los campos del consenso del
    /// COI 2020 para registrar lesiones y enfermedades en el deporte y su versión para para-deporte (2021):
    /// región y lado, tejido, mecanismo, aparición, contexto y relación con el equipo adaptado.
    /// La gravedad se mide en días de baja (días sin poder entrenar).
    /// </summary>
    [Table("HealthProblem")]
    public class HealthProblem
    {
        [Key]
        public Guid HealthProblemId { get; set; }

        public Guid OrganizationId { get; set; }

        public Guid AthleteId { get; set; }

        /// <summary>ES: Profesional que la registró.</summary>
        public Guid CreatedById { get; set; }

        /// <summary>ES: Especialidad de quien la registró (physio | doctor | trainer | psych).</summary>
        [MaxLength(12)]
        public string Specialty { get; set; } = "physio";

        /// <summary>ES: injury | illness.</summary>
        [MaxLength(10)]
        public string Kind { get; set; } = "injury";

        [MaxLength(30)]
        public string? Region { get; set; }

        /// <summary>ES: left | right | both | na.</summary>
        [MaxLength(10)]
        public string? Side { get; set; }

        [MaxLength(20)]
        public string? Tissue { get; set; }

        [MaxLength(20)]
        public string? Mechanism { get; set; }

        [MaxLength(200)]
        public string Diagnosis { get; set; } = string.Empty;

        /// <summary>ES: sudden | gradual.</summary>
        [MaxLength(10)]
        public string Onset { get; set; } = "sudden";

        /// <summary>ES: training | competition | other.</summary>
        [MaxLength(12)]
        public string Context { get; set; } = "training";

        /// <summary>ES: Relacionada con el equipo adaptado (silla, rampa, canaleta, casco con puntero).</summary>
        public bool AdaptiveEquipment { get; set; }

        public DateTime StartDate { get; set; }

        public DateTime? ExpectedReturn { get; set; }

        /// <summary>ES: available | restricted | unavailable.</summary>
        [MaxLength(12)]
        public string Availability { get; set; } = "restricted";

        /// <summary>ES: Indicación para el entrenador (lo único que él ve, junto con la disponibilidad).</summary>
        [MaxLength(300)]
        public string? Restriction { get; set; }

        /// <summary>ES: Día desde el que no puede entrenar (mientras Availability = unavailable).</summary>
        public DateTime? UnavailableSince { get; set; }

        /// <summary>ES: Días de baja acumulados en periodos anteriores ya cerrados.</summary>
        public int TimeLossDays { get; set; }

        /// <summary>ES: active | closed (alta).</summary>
        [MaxLength(10)]
        public string Status { get; set; } = "active";

        public DateTime? ClosedAt { get; set; }

        public Guid? ClosedById { get; set; }

        public DateTime CreatedAt { get; set; }

        public DateTime? UpdatedAt { get; set; }
    }

    /// <summary>ES: Nota de la historia clínica (formato SOAP), opcionalmente vinculada a un problema de salud.</summary>
    [Table("ClinicalNote")]
    public class ClinicalNote
    {
        [Key]
        public Guid ClinicalNoteId { get; set; }

        public Guid OrganizationId { get; set; }

        public Guid AthleteId { get; set; }

        public Guid AuthorId { get; set; }

        [MaxLength(12)]
        public string Specialty { get; set; } = "physio";

        /// <summary>ES: initial | followup | discharge | general.</summary>
        [MaxLength(10)]
        public string Type { get; set; } = "general";

        public Guid? HealthProblemId { get; set; }

        /// <summary>ES: Lo que cuenta el atleta.</summary>
        public string? Subjective { get; set; }

        /// <summary>ES: Hallazgos y evaluación.</summary>
        public string? Objective { get; set; }

        /// <summary>ES: Plan o tratamiento.</summary>
        public string? Plan { get; set; }

        public DateTime? NextControl { get; set; }

        /// <summary>ES: private (solo quien la escribió) | team (equipo biomédico).</summary>
        [MaxLength(10)]
        public string Visibility { get; set; } = "team";

        public DateTime CreatedAt { get; set; }

        public DateTime? UpdatedAt { get; set; }
    }

    /// <summary>ES: Antecedentes del atleta en la entidad (uno por atleta y entidad).</summary>
    [Table("ClinicalBackground")]
    public class ClinicalBackground
    {
        [Key]
        public Guid ClinicalBackgroundId { get; set; }

        public Guid OrganizationId { get; set; }

        public Guid AthleteId { get; set; }

        /// <summary>ES: Condición de salud de base y diagnósticos relevantes.</summary>
        public string? Conditions { get; set; }

        public string? Surgeries { get; set; }

        public string? Allergies { get; set; }

        public string? Medications { get; set; }

        public string? Notes { get; set; }

        public Guid UpdatedById { get; set; }

        public DateTime UpdatedAt { get; set; }
    }
}
