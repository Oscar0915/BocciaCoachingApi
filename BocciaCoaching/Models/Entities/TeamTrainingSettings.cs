using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: Reglas del equipo para las sesiones de entrenamiento de sus atletas: exigir que el atleta
    /// esté en el escenario (ubicación), exigir fotos de evidencia y limitar la velocidad de ejecución
    /// según el VPM (tiempo por bola) del atleta.
    /// </summary>
    [Table("TeamTrainingSettings")]
    public class TeamTrainingSettings
    {
        [Key]
        public Guid TeamId { get; set; }

        /// <summary>ES: Exigir que el atleta esté en el escenario para iniciar la sesión.</summary>
        public bool RequireLocation { get; set; }

        [MaxLength(150)]
        public string? VenueName { get; set; }
        public double? VenueLatitude { get; set; }
        public double? VenueLongitude { get; set; }

        /// <summary>ES: Radio (metros) alrededor del escenario en el que se acepta la ubicación.</summary>
        public int VenueRadiusMeters { get; set; } = 150;

        /// <summary>ES: Fotos de evidencia obligatorias para terminar la sesión.</summary>
        public bool RequirePhotos { get; set; }

        /// <summary>ES: Cuántas fotos (1-4) si son obligatorias.</summary>
        public int MinPhotos { get; set; } = 1;

        /// <summary>ES: No dejar marcar una tanda antes del tiempo mínimo según el tiempo por bola del atleta.</summary>
        public bool EnforcePace { get; set; } = true;

        /// <summary>ES: Lanzamientos por tanda por defecto del equipo (null o 0 = no dividir los ejercicios).</summary>
        public int? ThrowsPerSet { get; set; }

        public Guid? UpdatedById { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}
