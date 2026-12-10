namespace BocciaCoaching.Models.DTO.Team
{
    /// <summary>
    /// DTO para devolver información de miembros del equipo sin datos sensibles
    /// </summary>
    public class TeamMemberDto
    {
        public Guid UserId { get; set; }
        public string? Dni { get; set; }
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public string? Email { get; set; }
        public string? Address { get; set; }
        public string? Country { get; set; }
        /// <summary>ES: País ISO 3166-1 alfa-2 (p. ej. CO).</summary>
        public string? CountryCode { get; set; }
        /// <summary>ES: Departamento/estado ISO 3166-2 (p. ej. CO-COR).</summary>
        public string? SubdivisionCode { get; set; }
        /// <summary>ES: Municipio: DIVIPOLA (23001, Colombia) o IBGE (3550308, Brasil).</summary>
        public string? MunicipalityCode { get; set; }
        /// <summary>ES: Ciudad escrita a mano (países sin municipios en el catálogo).</summary>
        public string? City { get; set; }
        public string? Image { get; set; }
        public string? Category { get; set; }
        public DateTime? Seniority { get; set; }
        /// <summary>ES: Fecha de nacimiento (edad), sexo, mano dominante y club.</summary>
        public DateTime? BirthDate { get; set; }
        public string? Gender { get; set; }
        public string? DominantHand { get; set; }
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
        public string? Club { get; set; }
        /// <summary>ES: Perfil verificado (null: sin verificar) y qué se comprobó.</summary>
        public DateTime? VerifiedAt { get; set; }
        public string? VerifiedSummary { get; set; }
        public bool? Status { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}

