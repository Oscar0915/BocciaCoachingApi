using System.Text.Json;

namespace BocciaCoaching.Services.Biomedical
{
    /// <summary>
    /// ES: Valores admitidos en el registro de problemas de salud. Siguen el consenso del COI 2020 para
    /// registrar lesiones y enfermedades en el deporte y su versión para para-deporte (2021): región
    /// corporal, tejido, mecanismo (incluye transferencias y equipo adaptado), aparición y contexto.
    /// </summary>
    public static class BiomedCatalog
    {
        public static readonly string[] Specialties = ["physio", "doctor", "trainer", "psych"];
        public static readonly string[] Kinds = ["injury", "illness"];
        public static readonly string[] Regions =
        [
            "head", "neck", "shoulder", "upper_arm", "elbow", "forearm", "wrist", "hand",
            "chest", "upper_back", "lower_back", "abdomen", "pelvis", "hip", "thigh", "knee",
            "lower_leg", "ankle", "foot", "multiple", "other",
        ];
        public static readonly string[] Sides = ["left", "right", "both", "na"];
        public static readonly string[] Tissues =
            ["muscle", "tendon", "ligament", "cartilage", "bone", "nerve", "skin", "vessel", "stump", "organ", "other"];
        public static readonly string[] Mechanisms =
            ["overuse", "non_contact", "contact", "fall", "transfer", "equipment", "other"];
        public static readonly string[] Onsets = ["sudden", "gradual"];
        public static readonly string[] Contexts = ["training", "competition", "other"];
        public static readonly string[] Availabilities = ["available", "restricted", "unavailable"];
        public static readonly string[] NoteTypes = ["initial", "followup", "discharge", "general"];
        public static readonly string[] Visibilities = ["private", "team"];

        public static string SpecialtyLabel(string? s) => s switch
        {
            "doctor" => "médico",
            "trainer" => "preparador físico",
            "psych" => "psicólogo",
            _ => "fisioterapeuta",
        };

        /// <summary>ES: Gravedad según los días de baja (COI): sin baja, leve 1-7, moderada 8-28, grave más de 28.</summary>
        public static string Severity(int days) => days switch
        {
            <= 0 => "none",
            <= 7 => "mild",
            <= 28 => "moderate",
            _ => "severe",
        };
    }

    // ── Profesional ──────────────────────────────────────────────────

    public sealed class BiomedMembershipDto
    {
        public Guid MemberId { get; set; }
        public Guid OrganizationId { get; set; }
        public string OrganizationName { get; set; } = string.Empty;
        public string? OrganizationLogo { get; set; }
        public string Specialty { get; set; } = "physio";
        /// <summary>ES: Equipos que atiende (vacío = todos los atletas de la entidad).</summary>
        public List<string> ScopeTeams { get; set; } = new();
    }

    public sealed class BiomedProblemBriefDto
    {
        public Guid HealthProblemId { get; set; }
        public string Kind { get; set; } = "injury";
        public string? Region { get; set; }
        public string? Side { get; set; }
        public string Diagnosis { get; set; } = string.Empty;
        public string Availability { get; set; } = "restricted";
    }

    public sealed class BiomedAthleteRowDto
    {
        public Guid AthleteId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Category { get; set; }
        public List<string> Teams { get; set; } = new();
        /// <summary>ES: granted | pending | declined | revoked.</summary>
        public string Consent { get; set; } = "pending";
        /// <summary>ES: Último cuestionario (solo con autorización).</summary>
        public DateTime? LastWellnessDate { get; set; }
        public bool AnsweredToday { get; set; }
        public int? TotalScore { get; set; }
        public string? ReadinessLevel { get; set; }
        public int? Fatigue { get; set; }
        public int? Sleep { get; set; }
        public int? MusclePain { get; set; }
        public int? Stress { get; set; }
        public int? Mood { get; set; }
        public JsonElement? FollowUp { get; set; }
        public List<BiomedProblemBriefDto> ActiveProblems { get; set; } = new();
    }

    public sealed class BiomedWellnessDayDto
    {
        public DateTime Date { get; set; }
        public int TotalScore { get; set; }
        public string? ReadinessLevel { get; set; }
        public int Fatigue { get; set; }
        public int Sleep { get; set; }
        public int MusclePain { get; set; }
        public int Stress { get; set; }
        public int Mood { get; set; }
        public string? Observations { get; set; }
        public JsonElement? FollowUp { get; set; }
    }

    public sealed class HealthProblemDto
    {
        public Guid HealthProblemId { get; set; }
        public Guid AthleteId { get; set; }
        public string Kind { get; set; } = "injury";
        public string? Region { get; set; }
        public string? Side { get; set; }
        public string? Tissue { get; set; }
        public string? Mechanism { get; set; }
        public string Diagnosis { get; set; } = string.Empty;
        public string Onset { get; set; } = "sudden";
        public string Context { get; set; } = "training";
        public bool AdaptiveEquipment { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime? ExpectedReturn { get; set; }
        public string Availability { get; set; } = "restricted";
        public string? Restriction { get; set; }
        /// <summary>ES: active | closed.</summary>
        public string Status { get; set; } = "active";
        public DateTime? ClosedAt { get; set; }
        /// <summary>ES: Días de baja (sin poder entrenar), incluidos los de hoy si sigue sin poder.</summary>
        public int TimeLossDays { get; set; }
        /// <summary>ES: none | mild | moderate | severe (por días de baja).</summary>
        public string Severity { get; set; } = "none";
        /// <summary>ES: Día desde el inicio (1 = el día que empezó).</summary>
        public int Day { get; set; }
        public string Specialty { get; set; } = "physio";
        public Guid CreatedById { get; set; }
        public string? CreatedByName { get; set; }
        public int Notes { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public sealed class SaveHealthProblemDto
    {
        public string? Kind { get; set; }
        public string? Region { get; set; }
        public string? Side { get; set; }
        public string? Tissue { get; set; }
        public string? Mechanism { get; set; }
        public string? Diagnosis { get; set; }
        public string? Onset { get; set; }
        public string? Context { get; set; }
        public bool AdaptiveEquipment { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? ExpectedReturn { get; set; }
        public string? Availability { get; set; }
        public string? Restriction { get; set; }
    }

    public sealed class CloseHealthProblemDto
    {
        /// <summary>ES: Día del alta (por defecto, hoy).</summary>
        public DateTime? Date { get; set; }
    }

    public sealed class ClinicalNoteDto
    {
        public Guid ClinicalNoteId { get; set; }
        public string Type { get; set; } = "general";
        public string Specialty { get; set; } = "physio";
        public Guid AuthorId { get; set; }
        public string? AuthorName { get; set; }
        public bool Mine { get; set; }
        public Guid? HealthProblemId { get; set; }
        public string? Subjective { get; set; }
        public string? Objective { get; set; }
        public string? Plan { get; set; }
        public DateTime? NextControl { get; set; }
        public string Visibility { get; set; } = "team";
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public sealed class SaveClinicalNoteDto
    {
        public string? Type { get; set; }
        public Guid? HealthProblemId { get; set; }
        public string? Subjective { get; set; }
        public string? Objective { get; set; }
        public string? Plan { get; set; }
        public DateTime? NextControl { get; set; }
        public string? Visibility { get; set; }
    }

    public sealed class ClinicalBackgroundDto
    {
        public string? Conditions { get; set; }
        public string? Surgeries { get; set; }
        public string? Allergies { get; set; }
        public string? Medications { get; set; }
        public string? Notes { get; set; }
        public string? UpdatedByName { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public sealed class BiomedAthleteDetailDto
    {
        public Guid AthleteId { get; set; }
        public Guid OrganizationId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Category { get; set; }
        public int? Age { get; set; }
        public string? DominantHand { get; set; }
        public List<string> Teams { get; set; } = new();
        public string MySpecialty { get; set; } = "physio";
        public string Consent { get; set; } = "pending";
        public List<BiomedWellnessDayDto> Wellness { get; set; } = new();
        public ClinicalBackgroundDto Background { get; set; } = new();
        public List<HealthProblemDto> Problems { get; set; } = new();
        public List<ClinicalNoteDto> Notes { get; set; } = new();
    }

    // ── Atleta ───────────────────────────────────────────────────────

    public sealed class MyBiomedConsentDto
    {
        public Guid OrganizationId { get; set; }
        public string OrganizationName { get; set; } = string.Empty;
        public Guid ProfessionalId { get; set; }
        public string ProfessionalName { get; set; } = string.Empty;
        public string Specialty { get; set; } = "physio";
        /// <summary>ES: pending | granted | declined | revoked.</summary>
        public string Status { get; set; } = "pending";
        public DateTime? DecidedAt { get; set; }
    }

    public sealed class DecideBiomedConsentDto
    {
        public Guid OrganizationId { get; set; }
        public Guid ProfessionalId { get; set; }
        public bool Grant { get; set; }
    }

    // ── Entrenador ───────────────────────────────────────────────────

    /// <summary>ES: Lo que ve el entrenador de un problema de salud: disponibilidad e indicación, sin diagnóstico.</summary>
    public sealed class AthleteRestrictionDto
    {
        public Guid AthleteId { get; set; }
        public string? AthleteName { get; set; }
        public string Kind { get; set; } = "injury";
        public string? Region { get; set; }
        public string? Side { get; set; }
        public string Availability { get; set; } = "restricted";
        public string? Restriction { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime? ExpectedReturn { get; set; }
        public string Specialty { get; set; } = "physio";
    }
}
