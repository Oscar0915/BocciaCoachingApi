using System.ComponentModel.DataAnnotations;
using BocciaCoaching.Utils;

namespace BocciaCoaching.Models.DTO.Auth;

public class GoogleRegisterRequestDto : FirebaseLoginRequestDto
{
    [Required(ErrorMessage = "El nombre es requerido")]
    public string Name { get; set; } = string.Empty;

    /// <summary>ES: Nombres y apellidos por separado (app nueva). Sin ellos, se separa <see cref="Name"/>.</summary>
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string Region { get; set; } = string.Empty;
    /// <summary>ES: País ISO 3166-1 alfa-2 (opcional; tiene prioridad sobre Region).</summary>
    public string? CountryCode { get; set; }
    public Guid Rol { get; set; } = RoleIds.Coach;
    /// <summary>ES: Categoría (BC1…BC4). El atleta indica una; el entrenador, ninguna o varias separadas por coma.</summary>
    public string? Category { get; set; }
    /// <summary>ES: Código del enlace de invitación a un equipo (opcional): la invitación pasa a sus notificaciones.</summary>
    public string? InviteToken { get; set; }
    /// <summary>ES: Aceptó los términos y la política de tratamiento de datos (Ley 1581).</summary>
    public bool AcceptTerms { get; set; }
}
