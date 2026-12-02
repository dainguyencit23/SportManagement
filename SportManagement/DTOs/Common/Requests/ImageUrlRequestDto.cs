using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Common.Requests;

// ADDED: Request body for adding a sport center image.
/// <summary>The public URL of an uploaded image.</summary>
public class ImageUrlRequestDto
{
    [Required(ErrorMessage = "Image URL is required")]
    [Url]
    [StringLength(2048)]
    public string ImageUrl { get; set; } = string.Empty;
}
