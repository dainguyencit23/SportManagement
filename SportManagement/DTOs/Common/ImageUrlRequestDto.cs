using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Common.Requests;

public class ImageUrlRequestDto
{
    [Required(ErrorMessage = "Image URL is required")]
    [Url]
    [StringLength(2048)]
    public string ImageUrl { get; set; } = string.Empty;
}

