﻿namespace BocciaCoaching.Models.DTO.Auth
{
    public class LoginResponseDto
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
        /// <summary>ES: Nombres para mostrar del departamento y municipio.</summary>
        public string? SubdivisionName { get; set; }
        public string? MunicipalityName { get; set; }
        public string? Image { get; set; }
        public string? Category { get; set; }
        public DateTime? Seniority { get; set; }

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
        public Guid RolId { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        /// <summary>
        /// ES: Tokens de la sesión. El frontend debe enviar <c>Tokens.AccessToken</c> en la cabecera
        /// <c>Authorization: Bearer</c> y usar <c>Tokens.RefreshToken</c> en <c>/api/v1/auth/refresh</c>.
        /// </summary>
        public AuthTokensDto? Tokens { get; set; }

        /// <summary>
        /// ES: Si es true (p. ej. contraseña temporal asignada por el back office), la app debe llevar al
        /// usuario a cambiar la contraseña: el resto de la API responde 403 hasta que lo haga.
        /// </summary>
        public bool MustChangePassword { get; set; }
    }
}
