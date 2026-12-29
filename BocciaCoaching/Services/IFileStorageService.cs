using Microsoft.AspNetCore.Http;

namespace BocciaCoaching.Services
{
    /// <summary>ES: Archivo leído del almacenamiento. Quien lo recibe debe cerrar <see cref="Content"/>.</summary>
    public sealed record StoredFile(Stream Content, string ContentType, long? Length);

    /// <summary>
    /// ES: El almacenamiento no respondió. Hereda de ArgumentException para que quienes ya validan
    /// la subida devuelvan este mensaje al usuario.
    /// </summary>
    public sealed class FileStorageException(string message, Exception inner) : ArgumentException(message, inner);

    public interface IFileStorageService
    {
        /// <summary>ES: true si guarda en S3; false si guarda en el disco del servidor.</summary>
        bool IsRemote { get; }

        /// <summary>
        /// Guarda un archivo y devuelve la ruta relativa donde quedó almacenado
        /// </summary>
        Task<string> SaveFileAsync(IFormFile file, string subFolder);

        /// <summary>ES: Guarda una imagen que ya se validó y devuelve su ruta relativa.</summary>
        Task<string> SaveImageAsync(byte[] data, string contentType, string subFolder, CancellationToken ct = default);

        /// <summary>ES: Abre un archivo por su ruta relativa; null si no existe.</summary>
        Task<StoredFile?> OpenAsync(string relativePath, CancellationToken ct = default);

        /// <summary>
        /// Elimina un archivo por su ruta relativa
        /// </summary>
        Task DeleteFileAsync(string relativePath);
    }
}
