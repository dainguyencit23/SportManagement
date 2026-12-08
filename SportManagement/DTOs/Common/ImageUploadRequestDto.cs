using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Common.Requests;

public class ImageUploadRequestDto
{
    [Required(ErrorMessage = "Image file is required")]
    public IFormFile File { get; set; } = null!;
}

public class ImagesUploadRequestDto
{
    [Required(ErrorMessage = "At least one image file is required")]
    public List<IFormFile> Files { get; set; } = new();
}
