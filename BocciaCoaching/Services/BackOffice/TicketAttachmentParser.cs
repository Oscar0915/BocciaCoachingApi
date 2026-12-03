using BocciaCoaching.Models.DTO.BackOffice;

namespace BocciaCoaching.Services.BackOffice
{
    /// <summary>Imagen adjunta ya validada y lista para guardar.</summary>
    public sealed record ParsedTicketImage(string FileName, string ContentType, long SizeBytes, string Base64);

    /// <summary>
    /// ES: Valida las imágenes adjuntas a un ticket: data URL o base64 puro, PNG/JPEG/WebP
    /// (se comprueba la firma real del archivo, no solo el tipo declarado), máx. 5 por envío
    /// y 3 MB por imagen.
    /// </summary>
    public static class TicketAttachmentParser
    {
        public const int MaxFiles = 5;
        public const int MaxBytes = 3 * 1024 * 1024;

        public static bool TryParse(IEnumerable<TicketAttachmentUploadDto>? uploads, out List<ParsedTicketImage> images, out string? error)
        {
            images = new List<ParsedTicketImage>();
            error = null;
            if (uploads is null)
                return true;

            var list = uploads.Where(u => u is not null && !string.IsNullOrWhiteSpace(u.DataUrl)).ToList();
            if (list.Count > MaxFiles)
            {
                error = $"Puedes adjuntar como máximo {MaxFiles} imágenes por envío.";
                return false;
            }

            var index = 0;
            foreach (var upload in list)
            {
                index++;
                var raw = upload.DataUrl.Trim();
                var comma = raw.IndexOf(',');
                if (raw.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && comma > 0)
                    raw = raw[(comma + 1)..];

                byte[] bytes;
                try
                {
                    bytes = Convert.FromBase64String(raw);
                }
                catch (FormatException)
                {
                    error = $"La imagen {index} no tiene un formato válido.";
                    return false;
                }

                if (bytes.Length == 0)
                {
                    error = $"La imagen {index} está vacía.";
                    return false;
                }
                if (bytes.Length > MaxBytes)
                {
                    error = $"La imagen {index} supera el máximo de {MaxBytes / (1024 * 1024)} MB.";
                    return false;
                }

                var contentType = Sniff(bytes);
                if (contentType is null)
                {
                    error = $"La imagen {index} debe ser PNG, JPG o WebP.";
                    return false;
                }

                images.Add(new ParsedTicketImage(CleanName(upload.FileName, index, contentType), contentType, bytes.Length, Convert.ToBase64String(bytes)));
            }
            return true;
        }

        /// <summary>Tipo real de la imagen según su firma (PNG, JPEG o WebP); null si no es ninguno.</summary>
        public static string? Sniff(byte[] b)
        {
            if (b.Length >= 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47) return "image/png";
            if (b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return "image/jpeg";
            if (b.Length >= 12 && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F'
                && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P') return "image/webp";
            return null;
        }

        private static string CleanName(string? name, int index, string contentType)
        {
            var ext = contentType switch { "image/png" => ".png", "image/webp" => ".webp", _ => ".jpg" };
            var baseName = string.IsNullOrWhiteSpace(name) ? $"imagen-{index}" : Path.GetFileNameWithoutExtension(Path.GetFileName(name.Trim()));
            var safe = new string(baseName.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_' or ' ' or '.').ToArray()).Trim();
            if (safe.Length == 0) safe = $"imagen-{index}";
            if (safe.Length > 150) safe = safe[..150];
            return safe + ext;
        }
    }
}
