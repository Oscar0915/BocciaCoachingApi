using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Signature;
using BocciaCoaching.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Signature
{
    public interface IUserSignatureService
    {
        Task<ResponseContract<UserSignatureDto>> GetAsync(Guid userId, CancellationToken ct = default);
        Task<ResponseContract<UserSignatureDto>> SaveAsync(Guid userId, SaveUserSignatureDto dto, CancellationToken ct = default);
        Task<ResponseContract<bool>> DeleteAsync(Guid userId, CancellationToken ct = default);
    }

    /// <summary>ES: Firma del entrenador para los informes en PDF.</summary>
    public sealed class UserSignatureService(ApplicationDbContext context, ImageStore? imageStore = null) : IUserSignatureService
    {
        private const int MaxBytes = 400 * 1024;
        private static readonly string[] AllowedTypes = ["image/png", "image/jpeg"];

        public async Task<ResponseContract<UserSignatureDto>> GetAsync(Guid userId, CancellationToken ct = default)
        {
            var s = await context.UserSignatures.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == userId, ct);
            var base64 = s is null ? null : await ImageStore.Base64Async(imageStore, s.StorageKey, s.ImageBase64, ct);
            return s is null || base64 is null
                ? ResponseContract<UserSignatureDto>.NotFound("Aún no has cargado tu firma.")
                : ResponseContract<UserSignatureDto>.Ok(ToDto(s, base64));
        }

        public async Task<ResponseContract<UserSignatureDto>> SaveAsync(Guid userId, SaveUserSignatureDto dto, CancellationToken ct = default)
        {
            if (!TryParse(dto.ImageDataUrl, out var contentType, out var base64, out var error))
                return ResponseContract<UserSignatureDto>.Invalid(error);

            var key = imageStore is null
                ? null
                : await imageStore.TryPutAsync(Convert.FromBase64String(base64), contentType, ImageStore.Signatures, ct);
            var s = await context.UserSignatures.FirstOrDefaultAsync(x => x.UserId == userId, ct);
            var previous = s?.StorageKey;
            if (s is null)
            {
                s = new UserSignature { UserId = userId };
                context.UserSignatures.Add(s);
            }
            s.ContentType = contentType;
            s.ImageBase64 = key is null ? base64 : string.Empty;
            s.StorageKey = key;
            s.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            if (imageStore != null) await imageStore.DeleteAsync(previous);

            return ResponseContract<UserSignatureDto>.Ok(ToDto(s, base64), "Firma guardada.");
        }

        public async Task<ResponseContract<bool>> DeleteAsync(Guid userId, CancellationToken ct = default)
        {
            var key = await context.UserSignatures.Where(x => x.UserId == userId).Select(x => x.StorageKey).FirstOrDefaultAsync(ct);
            await context.UserSignatures.Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
            if (imageStore != null) await imageStore.DeleteAsync(key);
            return ResponseContract<bool>.Ok(true, "Firma eliminada.");
        }

        private static UserSignatureDto ToDto(UserSignature s, string base64) => new()
        {
            ImageDataUrl = $"data:{s.ContentType};base64,{base64}",
            UpdatedAt = s.UpdatedAt
        };

        private static bool TryParse(string? dataUrl, out string contentType, out string base64, out string error)
        {
            contentType = base64 = error = string.Empty;
            if (string.IsNullOrWhiteSpace(dataUrl) || !dataUrl.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                error = "La firma debe enviarse como imagen (data URL PNG o JPEG).";
                return false;
            }

            var comma = dataUrl.IndexOf(',');
            var header = comma > 0 ? dataUrl[5..comma] : string.Empty; // image/png;base64
            if (comma < 0 || !header.EndsWith(";base64", StringComparison.OrdinalIgnoreCase))
            {
                error = "Formato de imagen no válido.";
                return false;
            }

            contentType = header[..^7].ToLowerInvariant();
            if (contentType == "image/jpg") contentType = "image/jpeg";
            if (!AllowedTypes.Contains(contentType))
            {
                error = "La firma debe ser una imagen PNG o JPEG.";
                return false;
            }

            base64 = dataUrl[(comma + 1)..].Trim();
            byte[] bytes;
            try
            {
                bytes = Convert.FromBase64String(base64);
            }
            catch (FormatException)
            {
                error = "La imagen no es válida.";
                return false;
            }

            if (bytes.Length == 0)
            {
                error = "La imagen está vacía.";
                return false;
            }
            if (bytes.Length > MaxBytes)
            {
                error = "La imagen de la firma no puede superar 400 KB.";
                return false;
            }
            return true;
        }
    }
}
