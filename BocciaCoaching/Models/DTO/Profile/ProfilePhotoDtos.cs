using System.ComponentModel.DataAnnotations;

namespace BocciaCoaching.Models.DTO.Profile
{
    public class SaveProfilePhotoDto
    {
        /// <summary>Data URL (<c>data:image/jpeg;base64,...</c>) o base64 puro. PNG, JPEG o WebP de hasta 2 MB.</summary>
        [Required(ErrorMessage = "La imagen es requerida")]
        public string Image { get; set; } = string.Empty;
    }

    public class ProfilePhotoDto
    {
        /// <summary>Imagen en base64 (sin prefijo), igual que el campo <c>image</c> del usuario.</summary>
        public string? Image { get; set; }
        public string? ContentType { get; set; }
        public long SizeBytes { get; set; }
    }
}
