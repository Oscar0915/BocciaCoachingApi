namespace BocciaCoaching.Models.DTO.Signature
{
    public class UserSignatureDto
    {
        /// <summary>Imagen como data URL (<c>data:image/png;base64,...</c>).</summary>
        public string ImageDataUrl { get; set; } = string.Empty;
        public DateTime UpdatedAt { get; set; }
    }

    public class SaveUserSignatureDto
    {
        /// <summary>Data URL PNG o JPEG. Máximo 400 KB.</summary>
        public string ImageDataUrl { get; set; } = string.Empty;
    }
}
