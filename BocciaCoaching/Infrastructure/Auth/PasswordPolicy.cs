using System.Security.Cryptography;

namespace BocciaCoaching.Infrastructure.Auth;

/// <summary>
/// ES: Reglas para contraseñas nuevas (cambio, restablecimiento y las que asigna el back office):
/// de 8 a 128 caracteres, con al menos una letra y un número.
/// </summary>
public static class PasswordPolicy
{
    public const int MinLength = 8;
    public const int MaxLength = 128;

    public const string Description = "La contraseña debe tener entre 8 y 128 caracteres e incluir al menos una letra y un número.";

    /// <summary>ES: null si cumple; si no, el mensaje de error.</summary>
    public static string? Validate(string? password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < MinLength || password.Length > MaxLength ||
            !password.Any(char.IsLetter) || !password.Any(char.IsDigit))
            return Description;

        return null;
    }

    /// <summary>
    /// ES: Contraseña temporal aleatoria (criptográficamente segura) que cumple la política.
    /// Sin caracteres ambiguos (0/O, 1/l/I) para poder dictarla.
    /// </summary>
    public static string GenerateTemporary(int length = 12)
    {
        const string letters = "abcdefghijkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ";
        const string digits = "23456789";
        const string all = letters + digits;

        var chars = new char[length];
        chars[0] = letters[RandomNumberGenerator.GetInt32(letters.Length)];
        chars[1] = digits[RandomNumberGenerator.GetInt32(digits.Length)];
        for (var i = 2; i < length; i++)
            chars[i] = all[RandomNumberGenerator.GetInt32(all.Length)];

        // Mezcla (Fisher-Yates) para que la letra y el número no queden siempre al inicio.
        for (var i = chars.Length - 1; i > 0; i--)
        {
            var j = RandomNumberGenerator.GetInt32(i + 1);
            (chars[i], chars[j]) = (chars[j], chars[i]);
        }

        return new string(chars);
    }
}
