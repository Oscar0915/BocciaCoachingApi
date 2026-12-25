namespace BocciaCoaching.Models.DTO.User
{
    public class InfoUserRegisterDto
    {
        public InfoUserRegisterDto()
        {
            Name = string.Empty;
            Email = string.Empty;
            Password = string.Empty;
            Region = string.Empty;
            Rol = Guid.Empty;
            Category = string.Empty;


        }
        public string Name { get; set; }

        /// <summary>ES: Nombres y apellidos por separado (app nueva). Sin ellos, se separa <see cref="Name"/>.</summary>
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public string Email { get; set; }
        public string Region { get; set; }
        /// <summary>ES: País ISO 3166-1 alfa-2 elegido en el registro (opcional; tiene prioridad sobre Region).</summary>
        public string? CountryCode { get; set; }
        public string Password { get; set; }
        public Guid Rol { get; set; }
        public string? Category { get; set;}
        /// <summary>ES: Código del enlace de invitación a un equipo (opcional): la invitación pasa a sus notificaciones.</summary>
        public string? InviteToken { get; set; }
        /// <summary>ES: Aceptó los términos y la política de tratamiento de datos (Ley 1581).</summary>
        public bool AcceptTerms { get; set; }

    }
}
