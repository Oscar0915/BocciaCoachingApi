using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using System;
using System.IO;
using System.Linq;

namespace BocciaCoaching.Services
{
    public class DiskFileStorageService : IFileStorageService
    {
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<DiskFileStorageService> _logger;

        private static readonly string[] AllowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp" };

        public DiskFileStorageService(IWebHostEnvironment env, ILogger<DiskFileStorageService> logger)
        {
            _env = env;
            _logger = logger;
        }

        public Task DeleteFileAsync(string relativePath)
        {
            try
            {
                var cleaned = relativePath.TrimStart('/', '\\');
                var fullPath = Path.Combine(_env.WebRootPath, cleaned);
                if (File.Exists(fullPath))
                {
                    File.Delete(fullPath);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al eliminar archivo {path}", relativePath);
            }

            return Task.CompletedTask;
        }

        public async Task<string> SaveFileAsync(IFormFile file, string subFolder)
        {
            if (file == null || file.Length == 0)
                throw new ArgumentException("El archivo es inválido");

            if (file.Length > MaxBytes)
                throw new ArgumentException("La imagen pesa más de 5 MB.");

            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!AllowedExtensions.Contains(ext))
                throw new ArgumentException("Tipo de archivo no permitido");

            // El contenido debe ser de verdad una imagen (no basta con la extensión).
            var header = new byte[12];
            await using (var probe = file.OpenReadStream())
            {
                var read = await probe.ReadAsync(header);
                if (read < header.Length || !LooksLikeImage(header))
                    throw new ArgumentException("El archivo no es una imagen válida (JPG, PNG o WebP).");
            }

            var webRoot = _env.WebRootPath ?? "wwwroot";
            var targetFolder = Path.Combine(webRoot, "images", subFolder);
            Directory.CreateDirectory(targetFolder);

            // Generar nombre único
            var fileName = GenerateFileName(ext);
            var relativePath = Path.Combine("images", subFolder, fileName).Replace(Path.DirectorySeparatorChar, '/');
            var fullPath = Path.Combine(targetFolder, fileName);

            // Guardar
            using (var stream = new FileStream(fullPath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            return "/" + relativePath; // ruta relativa con slash inicial
        }

        /// <summary>ES: Tamaño máximo de una imagen subida.</summary>
        public const long MaxBytes = 5 * 1024 * 1024;

        /// <summary>ES: Firma de los formatos permitidos: JPEG, PNG y WebP (RIFF....WEBP).</summary>
        private static bool LooksLikeImage(byte[] h) =>
            (h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF) ||
            (h[0] == 0x89 && h[1] == 0x50 && h[2] == 0x4E && h[3] == 0x47) ||
            (h[0] == 0x52 && h[1] == 0x49 && h[2] == 0x46 && h[3] == 0x46 &&
             h[8] == 0x57 && h[9] == 0x45 && h[10] == 0x42 && h[11] == 0x50);

        private string GenerateFileName(string ext)
        {
            return $"{Guid.NewGuid():N}{ext}";
        }
    }
}


