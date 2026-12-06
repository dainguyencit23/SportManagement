using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Common.Requests;

// multipart/form-data, field name "file".
public class ImageUploadRequestDto
{
    [Required(ErrorMessage = "Image file is required")]
    public IFormFile File { get; set; } = null!;
}

// multipart/form-data, field name "files" (repeat it for each image).
public class ImagesUploadRequestDto
{
    [Required(ErrorMessage = "At least one image file is required")]
    public List<IFormFile> Files { get; set; } = new();
}
