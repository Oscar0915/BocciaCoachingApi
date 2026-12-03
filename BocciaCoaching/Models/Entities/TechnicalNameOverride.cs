using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: Nombre personalizado (por el administrador) de un componente técnico (Propulsión,
    /// SAREMAS+, 2x1, Escenarios) o de uno de sus ejercicios. <c>Code</c> vacío = el componente.
    /// Si no hay fila se usa el nombre de <c>MicroTemplateCatalog</c>.
    /// </summary>
    [Table("TechnicalNameOverride")]
    public class TechnicalNameOverride
    {
        [Key]
        public Guid TechnicalNameOverrideId { get; set; } = Guid.NewGuid();

        [MaxLength(30)]
        public string ComponentKey { get; set; } = string.Empty;

        [MaxLength(20)]
        public string Code { get; set; } = string.Empty;

        [MaxLength(80)]
        public string Name { get; set; } = string.Empty;

        public Guid? UpdatedById { get; set; }

        public DateTime UpdatedAt { get; set; }
    }
}
