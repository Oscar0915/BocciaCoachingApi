using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Profile;
using BocciaCoaching.Services.BackOffice;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Services.Profile
{
    public interface IProfilePhotoService
    {
        Task<ResponseContract<ProfilePhotoDto>> SaveAsync(Guid userId, SaveProfilePhotoDto dto, CancellationToken ct = default);
        Task<ResponseContract<bool>> DeleteAsync(Guid userId, CancellationToken ct = default);
    }

    /// <summary>
    /// ES: Foto de perfil del usuario autenticado. Se guarda en S3 y <c>User.Image</c>
    /// queda con su ruta; sin S3, como base64 sin prefijo. Se valida que sea una imagen real.
    /// </summary>
    public sealed class ProfilePhotoService(
        ApplicationDbContext context, ILogger<ProfilePhotoService> logger, ImageStore? imageStore = null) : IProfilePhotoService
    {
        public const int MaxBytes = 2 * 1024 * 1024;

        public async Task<ResponseContract<ProfilePhotoDto>> SaveAsync(Guid userId, SaveProfilePhotoDto dto, CancellationToken ct = default)
        {
            var raw = dto.Image.Trim();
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
                return ResponseContract<ProfilePhotoDto>.Invalid("La imagen no tiene un formato válido.");
            }

            if (bytes.Length == 0)
                return ResponseContract<ProfilePhotoDto>.Invalid("La imagen está vacía.");
            if (bytes.Length > MaxBytes)
                return ResponseContract<ProfilePhotoDto>.Invalid("La imagen supera el máximo de 2 MB.");

            var contentType = TicketAttachmentParser.Sniff(bytes);
            if (contentType is null)
                return ResponseContract<ProfilePhotoDto>.Invalid("La foto debe ser PNG, JPG o WebP.");

            var user = await context.Users.FirstOrDefaultAsync(u => u.UserId == userId, ct);
            if (user is null)
                return ResponseContract<ProfilePhotoDto>.NotFound("Usuario no encontrado.");

            var previous = user.Image;
            var image = (imageStore is null ? null : await imageStore.TryPutAsync(bytes, contentType, ImageStore.Avatars, ct))
                ?? Convert.ToBase64String(bytes);
            user.Image = image;
            user.UpdatedAt = DateTime.Now;
            await context.SaveChangesAsync(ct);
            if (imageStore != null) await imageStore.DeleteAsync(previous);
            logger.LogInformation("Foto de perfil actualizada para {UserId} ({Bytes} bytes)", userId, bytes.Length);

            return ResponseContract<ProfilePhotoDto>.Ok(
                new ProfilePhotoDto { Image = image, ContentType = contentType, SizeBytes = bytes.Length },
                "Foto de perfil actualizada");
        }

        public async Task<ResponseContract<bool>> DeleteAsync(Guid userId, CancellationToken ct = default)
        {
            var user = await context.Users.FirstOrDefaultAsync(u => u.UserId == userId, ct);
            if (user is null)
                return ResponseContract<bool>.NotFound("Usuario no encontrado.");

            var previous = user.Image;
            user.Image = null;
            user.UpdatedAt = DateTime.Now;
            await context.SaveChangesAsync(ct);
            if (imageStore != null) await imageStore.DeleteAsync(previous);
            return ResponseContract<bool>.Ok(true, "Foto de perfil eliminada");
        }
    }
}
