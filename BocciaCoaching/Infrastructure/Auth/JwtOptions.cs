namespace BocciaCoaching.Infrastructure.Auth;

/// <summary>
/// ES: Configuración de los tokens (sección "Jwt" de la configuración).
/// La clave de firma NUNCA va en appsettings.json: se define con la variable de entorno
/// <c>Jwt__SigningKey</c> (mínimo 32 bytes aleatorios, p. ej. <c>openssl rand -base64 48</c>).
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    /// <summary>Clave HMAC-SHA256 para firmar los tokens. Mínimo 32 bytes (UTF-8).</summary>
    public string SigningKey { get; set; } = string.Empty;

    public string Issuer { get; set; } = "BocciaCoaching.Api";

    /// <summary>Audiencia de los access tokens (los consume el frontend).</summary>
    public string Audience { get; set; } = "BocciaCoaching.Client";

    /// <summary>Audiencia exclusiva de los tokens de restablecimiento de contraseña.</summary>
    public string PasswordResetAudience { get; set; } = "BocciaCoaching.PasswordReset";

    /// <summary>
    /// Vida del access token: 12 horas (720 min), lo que dura una jornada de entrenamiento, para
    /// que el token no venza a mitad de una sesión aunque el celular quede sin conexión o en
    /// segundo plano. Al renovar se comprueba que la cuenta siga activa y con los mismos roles;
    /// desactivar a un usuario corta su refresh token de inmediato, pero el access token que ya
    /// tiene sigue valiendo hasta que venza (máximo 12 horas).
    /// </summary>
    public int AccessTokenMinutes { get; set; } = 720;

    /// <summary>
    /// Vida del refresh token. Es deslizante: cada renovación lo rota y reinicia el plazo, así que
    /// mientras la app se use al menos una vez en este período la sesión no expira.
    /// </summary>
    public int RefreshTokenDays { get; set; } = 30;

    /// <summary>Vida del token de restablecimiento de contraseña (de un solo uso).</summary>
    public int PasswordResetTokenMinutes { get; set; } = 10;

    /// <summary>
    /// Ventana en la que reutilizar un refresh token recién rotado se considera una carrera
    /// del cliente (p. ej. dos pestañas) y no un robo.
    /// </summary>
    public int RefreshReuseGraceSeconds { get; set; } = 30;
}
