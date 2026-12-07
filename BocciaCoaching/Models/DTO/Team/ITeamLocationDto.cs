namespace BocciaCoaching.Models.DTO.Team
{
    /// <summary>ES: Ubicación de un equipo (texto de compatibilidad + códigos del catálogo geográfico).</summary>
    public interface ITeamLocationDto
    {
        string? Country { get; set; }
        string? Region { get; set; }
        string? CountryCode { get; set; }
        string? SubdivisionCode { get; set; }
        string? MunicipalityCode { get; set; }
        string? City { get; set; }
    }
}
