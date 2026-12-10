namespace BocciaCoaching.Models.DTO.Team
{
    public class RequestUpdateTeamDto : ITeamLocationDto
    {
        public RequestUpdateTeamDto()
        {

        }
        public Guid TeamId { get; set; }

        /// <summary>ES: Nombre y descripción (null = no se cambian).</summary>
        public string? NameTeam { get; set; }
        public string? Description { get; set; }

        /// <summary>ES: Foto del equipo: data URL o base64 de PNG/JPG/WebP (máx. 2 MB). Null = no se cambia.</summary>
        public string? Image { get; set; }

        /// <summary>ES: true quita la foto del equipo.</summary>
        public bool? RemoveImage { get; set; }

        /// <summary>ES: Modalidades (null = no se cambian).</summary>
        public bool? Pairs { get; set; }
        public bool? Teams { get; set; }
        public bool? Bc1 { get; set; }
        public bool? Bc2 { get; set; }
        public bool? Bc3 { get; set; }
        public bool? Bc4 { get; set; }
        /// <summary>ES: Nivel del equipo: club | liga | regional | federacion.</summary>
        public string? Level { get; set; }
        public string? Country { get; set;  }
        public string? Region { get; set;  }
        /// <summary>ES: País ISO 3166-1 alfa-2 (p. ej. CO).</summary>
        public string? CountryCode { get; set; }
        /// <summary>ES: Departamento/estado ISO 3166-2 (p. ej. CO-COR).</summary>
        public string? SubdivisionCode { get; set; }
        /// <summary>ES: Municipio: DIVIPOLA (23001, Colombia) o IBGE (3550308, Brasil).</summary>
        public string? MunicipalityCode { get; set; }
        /// <summary>ES: Ciudad escrita a mano (países sin municipios en el catálogo).</summary>
        public string? City { get; set; }
    }
}
