using System.ComponentModel.DataAnnotations;

namespace BocciaCoaching.Models.DTO.User
{
    public class UpdateUserInfoDto
    {
        [Required(ErrorMessage = "El ID del usuario es requerido")]
        public Guid UserId { get; set; }

        [StringLength(20, ErrorMessage = "El DNI no puede tener más de 20 caracteres")]
        public string? Dni { get; set; }

        [StringLength(100, ErrorMessage = "El nombre no puede tener más de 100 caracteres")]
        public string? FirstName { get; set; }

        [StringLength(100, ErrorMessage = "El apellido no puede tener más de 100 caracteres")]
        public string? LastName { get; set; }

        [EmailAddress(ErrorMessage = "El formato del email no es válido")]
        [StringLength(255, ErrorMessage = "El email no puede tener más de 255 caracteres")]
        public string? Email { get; set; }

        [StringLength(200, ErrorMessage = "La dirección no puede tener más de 200 caracteres")]
        public string? Address { get; set; }

        [StringLength(100, ErrorMessage = "El país no puede tener más de 100 caracteres")]
        public string? Country { get; set; }

        /// <summary>ES: País ISO 3166-1 alfa-2 (p. ej. CO).</summary>
        public string? CountryCode { get; set; }
        /// <summary>ES: Departamento/estado ISO 3166-2 (p. ej. CO-COR).</summary>
        public string? SubdivisionCode { get; set; }
        /// <summary>ES: Municipio: DIVIPOLA (23001, Colombia) o IBGE (3550308, Brasil).</summary>
        public string? MunicipalityCode { get; set; }
        /// <summary>ES: Ciudad escrita a mano (países sin municipios en el catálogo).</summary>
        public string? City { get; set; }

        [StringLength(500, ErrorMessage = "La URL de la imagen no puede tener más de 500 caracteres")]
        public string? Image { get; set; }

        [StringLength(50, ErrorMessage = "La categoría no puede tener más de 50 caracteres")]
        public string? Category { get; set; }

        /// <summary>ES: Fecha en la que empezó en la boccia.</summary>
        public DateTime? Seniority { get; set; }

        // Datos personales y deportivos. Textos: null = no cambia, vacío = se borra.

        /// <summary>ES: Fecha de nacimiento.</summary>
        public DateTime? BirthDate { get; set; }
        /// <summary>ES: femenino | masculino.</summary>
        public string? Gender { get; set; }
        /// <summary>ES: CC | TI | CE | PA | RC | PPT | OTRO.</summary>
        public string? DocumentType { get; set; }
        public string? Phone { get; set; }
        public string? EmergencyContactName { get; set; }
        public string? EmergencyContactPhone { get; set; }
        /// <summary>ES: derecha | izquierda | ambas.</summary>
        public string? DominantHand { get; set; }

        // Tallas y medidas. Números: null = no cambia, 0 = se borra. Textos: vacío = se borra.
        /// <summary>ES: Estatura en centímetros.</summary>
        public double? HeightCm { get; set; }
        /// <summary>ES: Peso en kilogramos.</summary>
        public double? WeightKg { get; set; }
        /// <summary>ES: Talla de camiseta (XS…XXXL o talla infantil).</summary>
        public string? ShirtSize { get; set; }
        /// <summary>ES: Talla de chaqueta o sudadera superior.</summary>
        public string? JacketSize { get; set; }
        /// <summary>ES: Talla de pantalón o sudadera.</summary>
        public string? PantsSize { get; set; }
        /// <summary>ES: Talla de calzado (p. ej. 38, 40.5).</summary>
        public string? ShoeSize { get; set; }
        /// <summary>ES: Observaciones de medidas o adaptaciones (silla, prótesis, corte especial).</summary>
        public string? SizeNotes { get; set; }
        public string? SportAssistant { get; set; }
        public string? Club { get; set; }

        public bool? Status { get; set; }
    }
}
