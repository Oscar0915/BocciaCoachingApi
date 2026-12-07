﻿using BocciaCoaching.Models.Interfaces;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    [Table("User")]
    public class User: IAuditable
    {
        /// <summary>
        /// ES: Identificador del usuario
        /// EN: 
        /// </summary>
        [Key]
        public Guid UserId { get; set; }
        /// <summary>
        /// ES: Numero de identificación 
        /// EN: 
        /// </summary>
        public string? Dni { get; set; }
        /// <summary>
        /// ES: Nombres del usuario
        /// EN: 
        /// </summary>
        public string? FirstName { get; set; }

        /// <summary>
        /// ES: Apellidos del usuario
        /// EN: 
        /// </summary>
        public string? LastName { get; set; }
        /// <summary>
        /// ES: Correo del usuario
        /// EN: 
        /// </summary>
        public string? Email { get; set; }
        /// <summary>
        /// ES: Contraseña del usuario
        /// EN: 
        /// </summary>
        public string? Password { get; set; }
        /// <summary>
        /// ES: Dirección del usuario
        /// EN: 
        /// </summary>
        public string? Address { get; set; }
        /// <summary>
        /// ES: Pais del usuario
        /// EN: 
        /// </summary>
        public string? Country { get; set; }
        /// <summary>ES: País ISO 3166-1 alfa-2 (p. ej. CO).</summary>
        [MaxLength(2)]
        public string? CountryCode { get; set; }
        /// <summary>ES: Departamento/estado ISO 3166-2 (p. ej. CO-COR).</summary>
        [MaxLength(10)]
        public string? SubdivisionCode { get; set; }
        /// <summary>ES: Municipio: DIVIPOLA en Colombia (23001) o IBGE en Brasil (3550308).</summary>
        [MaxLength(10)]
        public string? MunicipalityCode { get; set; }
        /// <summary>ES: Ciudad escrita a mano cuando el país no tiene municipios en el catálogo.</summary>
        [MaxLength(100)]
        public string? City { get; set; }
        /// <summary>
        /// ES: Foto de perfil del usuario
        /// EN: 
        /// </summary>
        public string? Image {get; set; }
        /// <summary>
        /// ES: Categoría del usuario
        /// EN: 
        /// </summary>
        public string? Category { get; set; }
        /// <summary>
        /// ES: Tiempo en Boccia
        /// EN: 
        /// </summary>
        public DateTime? Seniority { get; set; }
        /// <summary>
        /// ES: Estado del usuario
        /// EN: 
        /// </summary>
        public bool? Status { get; set; } = true;

        public ICollection<UserRol>? UserRoles { get; set; }
        /// <summary>
        /// ES: Sesion activa
        /// EN: 
        /// </summary>
        public Session? Session { get; set; }
        
        /// <summary>
        /// ES: Suscripciones del usuario
        /// EN: User subscriptions
        /// </summary>
        public ICollection<Subscription>? Subscriptions { get; set; }
        
        /// <summary>
        /// ES: Pagos del usuario
        /// EN: User payments
        /// </summary>
        public ICollection<Payment>? Payments { get; set; }
        
        /// <summary>ES: Último inicio de sesión exitoso (UTC).</summary>
        public DateTime? LastLoginAt { get; set; }

        /// <summary>ES: Si es true, el usuario debe cambiar la contraseña antes de usar la app (p. ej. contraseña temporal).</summary>
        public bool MustChangePassword { get; set; }

        /// <summary>
        /// ES: Bloqueo de la cuenta desde el back office (UTC). Mientras tenga valor no puede iniciar sesión.
        /// Es independiente de <see cref="Status"/>, que el propio usuario puede modificar.
        /// </summary>
        public DateTime? DisabledAt { get; set; }

        [MaxLength(250)]
        public string? DisabledReason { get; set; }

        public DateTime CreatedAt { get ; set ; }
        public DateTime? UpdatedAt { get ; set ; }
    }
}
