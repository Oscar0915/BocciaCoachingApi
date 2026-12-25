using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: Funcionalidad del catálogo que el administrador apagó para toda la app. Sin fila = disponible.
    /// Una funcionalidad no disponible no se ofrece en los planes y no aparece en la app.
    /// </summary>
    [Table("FeatureAvailability")]
    public class FeatureAvailability
    {
        [Key]
        [MaxLength(80)]
        public string FeatureKey { get; set; } = string.Empty;

        public bool Available { get; set; } = true;

        public DateTime UpdatedAt { get; set; }
        public Guid? UpdatedById { get; set; }
    }
}
