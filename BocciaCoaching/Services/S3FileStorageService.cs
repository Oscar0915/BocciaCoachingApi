using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace BocciaCoaching.Services
{
    /// <summary>ES: Sección "Storage". Sin Bucket, las imágenes se guardan como antes de usar S3.</summary>
    public sealed class StorageOptions
    {
        public const string SectionName = "Storage";

        public string? Bucket { get; set; }

        public string Region { get; set; } = "us-east-2";
    }

    /// <summary>
    /// ES: Guarda las imágenes en un bucket privado de Amazon S3. La clave es la misma ruta relativa que se
    /// guarda en la base de datos (images/sessions/...), así que las direcciones no cambian y las entrega
    /// la API. Las credenciales salen del rol de la instancia EC2 o de AWS_ACCESS_KEY_ID.
    /// </summary>
    public sealed class S3FileStorageService(
        IAmazonS3 s3, IOptions<StorageOptions> options, DiskFileStorageService disk,
        ILogger<S3FileStorageService> logger) : IFileStorageService
    {
        private readonly string _bucket = options.Value.Bucket
            ?? throw new InvalidOperationException("Falta Storage:Bucket.");

        private static string KeyOf(string relativePath) => relativePath.TrimStart('/', '\\');

        public bool IsRemote => true;

        public async Task<string> SaveFileAsync(IFormFile file, string subFolder)
        {
            var (extension, contentType) = await ImageUpload.ValidateAsync(file);
            await using var input = file.OpenReadStream();
            return await PutAsync(input, extension, contentType, subFolder, CancellationToken.None);
        }

        public async Task<string> SaveImageAsync(byte[] data, string contentType, string subFolder, CancellationToken ct = default)
        {
            using var input = new MemoryStream(data, writable: false);
            return await PutAsync(input, ImageUpload.ExtensionOf(contentType), contentType, subFolder, ct);
        }

        public async Task<StoredFile?> OpenAsync(string relativePath, CancellationToken ct = default)
        {
            try
            {
                var found = await s3.GetObjectAsync(new GetObjectRequest { BucketName = _bucket, Key = KeyOf(relativePath) }, ct);
                return new StoredFile(found.ResponseStream, found.Headers.ContentType ?? "application/octet-stream", found.ContentLength);
            }
            catch (AmazonS3Exception e) when (e.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }
        }

        public async Task DeleteFileAsync(string relativePath)
        {
            // Fotos anteriores a S3: pueden seguir en el disco del servidor.
            await disk.DeleteFileAsync(relativePath);
            try
            {
                await s3.DeleteObjectAsync(new DeleteObjectRequest { BucketName = _bucket, Key = KeyOf(relativePath) });
            }
            catch (Exception e)
            {
                // Un archivo huérfano no debe impedir que el usuario borre su contenido.
                logger.LogError(e, "No se pudo borrar {Path} de S3", relativePath);
            }
        }

        private async Task<string> PutAsync(Stream input, string extension, string contentType, string subFolder, CancellationToken ct)
        {
            var key = $"images/{subFolder}/{Guid.NewGuid():N}{extension}";
            try
            {
                await s3.PutObjectAsync(new PutObjectRequest
                {
                    BucketName = _bucket,
                    Key = key,
                    InputStream = input,
                    AutoCloseStream = false,
                    ContentType = contentType,
                }, ct);
            }
            catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                logger.LogError(e, "No se pudo guardar {Key} en S3", key);
                throw new FileStorageException("No se pudo guardar la imagen. Inténtalo de nuevo en un momento.", e);
            }
            return "/" + key;
        }
    }
}
