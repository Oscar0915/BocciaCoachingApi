using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: Plantilla de microciclo personalizada por un entrenador para un tipo (ordinario, choque…):
    /// % de cada día, % de cada componente y peso de cada ejercicio, en JSON.
    /// Si no existe, se usa la plantilla por defecto de <c>MicroTemplateCatalog</c>.
    /// </summary>
    [Table("CoachMicroTemplate")]
    public class CoachMicroTemplate
    {
        [Key]
        public Guid CoachMicroTemplateId { get; set; } = Guid.NewGuid();

        public Guid CoachId { get; set; }

        [MaxLength(30)]
        public string TypeKey { get; set; } = string.Empty;

        public string Json { get; set; } = string.Empty;

        public DateTime UpdatedAt { get; set; }
    }
}
