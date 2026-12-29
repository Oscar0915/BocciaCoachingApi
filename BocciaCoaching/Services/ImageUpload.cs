using Microsoft.AspNetCore.Http;

namespace BocciaCoaching.Services
{
    /// <summary>ES: Validación común de las imágenes subidas, sin importar dónde se guarden.</summary>
    public static class ImageUpload
    {
        /// <summary>ES: Tamaño máximo de una imagen subida.</summary>
        public const long MaxBytes = 5 * 1024 * 1024;

        private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".webp" };

        /// <summary>ES: Valida el archivo y devuelve su extensión y su tipo real, según el contenido.</summary>
        public static async Task<(string Extension, string ContentType)> ValidateAsync(IFormFile? file)
        {
            if (file == null || file.Length == 0)
                throw new ArgumentException("El archivo es inválido");
            if (file.Length > MaxBytes)
                throw new ArgumentException("La imagen pesa más de 5 MB.");
            if (!AllowedExtensions.Contains(Path.GetExtension(file.FileName).ToLowerInvariant()))
                throw new ArgumentException("Tipo de archivo no permitido");

            // El contenido debe ser de verdad una imagen (no basta con la extensión).
            var header = new byte[12];
            await using var probe = file.OpenReadStream();
            var read = await probe.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false);
            var type = read < header.Length ? null : DetectType(header);
            if (type == null)
                throw new ArgumentException("El archivo no es una imagen válida (JPG, PNG o WebP).");
            return (ExtensionOf(type), type);
        }

        /// <summary>ES: Firma de los formatos permitidos: JPEG, PNG y WebP (RIFF....WEBP).</summary>
        public static string? DetectType(ReadOnlySpan<byte> h)
        {
            if (h.Length >= 3 && h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF) return "image/jpeg";
            if (h.Length >= 4 && h[0] == 0x89 && h[1] == 0x50 && h[2] == 0x4E && h[3] == 0x47) return "image/png";
            if (h.Length >= 12 && h[0] == 0x52 && h[1] == 0x49 && h[2] == 0x46 && h[3] == 0x46 &&
                h[8] == 0x57 && h[9] == 0x45 && h[10] == 0x42 && h[11] == 0x50) return "image/webp";
            return null;
        }

        public static string ExtensionOf(string contentType) => contentType switch
        {
            "image/jpeg" => ".jpg",
            "image/png" => ".png",
            "image/webp" => ".webp",
            "application/pdf" => ".pdf",
            _ => throw new ArgumentException("Tipo de archivo no permitido"),
        };
    }
}
