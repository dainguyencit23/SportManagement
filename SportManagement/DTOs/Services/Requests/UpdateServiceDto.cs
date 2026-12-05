using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Services
{
    public class UpdateServiceDto
    {
        [Required(ErrorMessage = "Service name is required")]
        public string ServiceName { get; set; } = string.Empty;
        [Required(ErrorMessage = "Price is required")]
        public decimal Price { get; set; } = 0m;
        public string? Type { get; set; }
        public string? Description { get; set; }
        // ADDED: Fields of the service's center that offer it; null keeps the current links.
        public List<Guid>? FieldIds { get; set; }
    }
}
