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
        public string? Image { get; set; }
        public string? Category { get; set; }
        public DateTime? Seniority { get; set; }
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
