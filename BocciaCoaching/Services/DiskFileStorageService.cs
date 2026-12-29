using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace BocciaCoaching.Services
{
    /// <summary>ES: Guarda las imágenes en wwwroot. Se usa en desarrollo o cuando no hay bucket configurado.</summary>
    public class DiskFileStorageService(IWebHostEnvironment env, ILogger<DiskFileStorageService> logger) : IFileStorageService
    {
        private string Root => env.WebRootPath ?? "wwwroot";

        public bool IsRemote => false;

        public async Task<string> SaveFileAsync(IFormFile file, string subFolder)
        {
            var (extension, _) = await ImageUpload.ValidateAsync(file);
            await using var input = file.OpenReadStream();
            return await WriteAsync(input, extension, subFolder, CancellationToken.None);
        }

        public async Task<string> SaveImageAsync(byte[] data, string contentType, string subFolder, CancellationToken ct = default)
        {
            using var input = new MemoryStream(data, writable: false);
            return await WriteAsync(input, ImageUpload.ExtensionOf(contentType), subFolder, ct);
        }

        // Los archivos de wwwroot los entrega UseStaticFiles; aquí no hay nada más que buscar.
        public Task<StoredFile?> OpenAsync(string relativePath, CancellationToken ct = default) =>
            Task.FromResult<StoredFile?>(null);

        public Task DeleteFileAsync(string relativePath)
        {
            try
            {
                var fullPath = Path.Combine(Root, relativePath.TrimStart('/', '\\'));
                if (File.Exists(fullPath)) File.Delete(fullPath);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error al eliminar archivo {path}", relativePath);
            }

            return Task.CompletedTask;
        }

        private async Task<string> WriteAsync(Stream input, string extension, string subFolder, CancellationToken ct)
        {
            var folder = Path.Combine(Root, "images", subFolder);
            Directory.CreateDirectory(folder);
            var fileName = $"{Guid.NewGuid():N}{extension}";
            await using var output = new FileStream(Path.Combine(folder, fileName), FileMode.CreateNew);
            await input.CopyToAsync(output, ct);
            return $"/images/{subFolder}/{fileName}";
        }
    }
}
