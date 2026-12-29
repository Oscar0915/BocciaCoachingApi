using Microsoft.Extensions.Caching.Memory;

namespace BocciaCoaching.Services
{
    /// <summary>
    /// ES: Punto único para guardar las imágenes que antes iban en base64 a la base de datos. Con S3 activo
    /// se guarda el archivo en el bucket y en la base de datos queda solo su ruta (/images/...); sin S3,
    /// <see cref="TryPutAsync"/> devuelve null y quien llama guarda el contenido como antes.
    /// </summary>
    public sealed class ImageStore(IFileStorageService storage, IMemoryCache cache, ILogger<ImageStore> logger)
    {
        // Carpetas con dirección directa (/images/avatars/...): el nombre es un GUID que no se puede adivinar.
        public const string Avatars = "avatars";
        public const string Teams = "teams";

        // Todo lo que está en private/ solo sale por endpoints que revisan permisos.
        public const string Organizations = "private/organizations";
        public const string Signatures = "private/signatures";
        public const string Receipts = "private/receipts";
        public const string Verifications = "private/verifications";
        public const string Tickets = "private/tickets";

        /// <summary>ES: true si el valor es una ruta del almacenamiento y no una imagen en base64 o una URL.</summary>
        public static bool IsPath(string? value) =>
            value is { Length: <= 200 } && value.StartsWith("/images/", StringComparison.Ordinal);

        /// <summary>ES: Guarda en S3 y devuelve la ruta; null si S3 no está activo.</summary>
        public async Task<string?> TryPutAsync(byte[] data, string contentType, string folder, CancellationToken ct = default) =>
            storage.IsRemote ? await storage.SaveImageAsync(data, contentType, folder, ct) : null;

        /// <summary>ES: Contenido de una ruta; null si el archivo no existe.</summary>
        public async Task<byte[]?> BytesAsync(string path, CancellationToken ct = default)
        {
            var file = await storage.OpenAsync(path, ct);
            if (file is null) return null;
            await using var content = file.Content;
            using var buffer = new MemoryStream();
            await content.CopyToAsync(buffer, ct);
            return buffer.ToArray();
        }

        /// <summary>ES: Contenido en base64: de S3 si hay ruta; si no, el que está en la base de datos.</summary>
        public static async Task<string?> Base64Async(ImageStore? store, string? path, string data, CancellationToken ct = default)
        {
            if (path is null) return data;
            var bytes = store is null ? null : await store.BytesAsync(path, ct);
            return bytes is null ? null : Convert.ToBase64String(bytes);
        }

        /// <summary>
        /// ES: Imagen como data URL, el formato que esperan las apps instaladas para el logo de la entidad.
        /// Se guarda en memoria porque sale en listas; una ruta nunca cambia de contenido.
        /// </summary>
        public async Task<string?> DataUrlAsync(string path, CancellationToken ct = default)
        {
            var key = $"data-url:{path}";
            if (cache.TryGetValue(key, out string? cached)) return cached;
            try
            {
                var bytes = await BytesAsync(path, ct);
                if (bytes is null) return null;
                var url = $"data:{ImageUpload.DetectType(bytes) ?? "image/png"};base64,{Convert.ToBase64String(bytes)}";
                cache.Set(key, url, new MemoryCacheEntryOptions { SlidingExpiration = TimeSpan.FromMinutes(30) });
                return url;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                // Sin el logo, la pantalla de la entidad debe seguir abriendo.
                logger.LogError(e, "No se pudo leer {Path}", path);
                return null;
            }
        }

        /// <summary>ES: Borra los archivos indicados; ignora base64, URL externas y valores vacíos.</summary>
        public async Task DeleteAsync(params string?[] paths)
        {
            foreach (var path in paths.Where(IsPath)) await storage.DeleteFileAsync(path!);
        }
    }
}
