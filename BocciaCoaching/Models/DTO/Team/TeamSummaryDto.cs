namespace BocciaCoaching.Models.DTO.Team
{
    /// <summary>
    /// DTO que representa el resumen de un equipo incluyendo la cantidad de integrantes
    /// </summary>
    public class TeamSummaryDto
    {
        public Guid TeamId { get; set; }
        public string? NameTeam { get; set; }
        public string? Description { get; set; }
        public Guid CoachId { get; set; }
        public bool? Status { get; set; }
        public string? Image { get; set; }
        public bool? Bc1 { get; set; }
        public bool? Bc2 { get; set; }
        public bool? Bc3 { get; set; }
        public bool? Bc4 { get; set; }
        /// <summary>ES: Nivel del equipo: club | liga | regional | federacion.</summary>
        public string? Level { get; set; }
        public bool? Pairs { get; set; }
        public bool? Teams { get; set; }
        public string? Country { get; set; }
        public string? Region { get; set; }
        /// <summary>ES: País ISO 3166-1 alfa-2 (p. ej. CO).</summary>
        public string? CountryCode { get; set; }
        /// <summary>ES: Departamento/estado ISO 3166-2 (p. ej. CO-COR).</summary>
        public string? SubdivisionCode { get; set; }
        /// <summary>ES: Municipio: DIVIPOLA (23001, Colombia) o IBGE (3550308, Brasil).</summary>
        public string? MunicipalityCode { get; set; }
        /// <summary>ES: Ciudad escrita a mano (países sin municipios en el catálogo).</summary>
        public string? City { get; set; }
        public DateTime? CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        /// <summary>
        /// Cantidad de integrantes del equipo
        /// </summary>
        public int MemberCount { get; set; }

        /// <summary>
        /// ES: Entidad dueña del equipo (null: equipo propio del entrenador). En los equipos de una
        /// entidad solo ella agrega integrantes: el entrenador no puede invitar atletas ni entrenadores.
        /// </summary>
        public Guid? OrganizationId { get; set; }
        public string? OrganizationName { get; set; }
    }
}

