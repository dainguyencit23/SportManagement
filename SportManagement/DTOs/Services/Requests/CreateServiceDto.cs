using SportManagement.Models;
using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Services
{
    public class CreateServiceDto
    {
        [Required(ErrorMessage = "Service name is required")]
        public string ServiceName { get; set; } = string.Empty;
        [Required(ErrorMessage = "Price is required")]
        public decimal Price { get; set; } = 0m;
        public string? Type { get; set; }
        public string? Description { get; set; }
        public ServiceStatus Status { get; set; } = ServiceStatus.Active;
        // ADDED: The owner's sport center that sells the service.
        [Required(ErrorMessage = "Sport center is required")]
        public Guid SportCenterId { get; set; }
        // ADDED: Fields of that center that offer the service; null or empty means none yet.
        public List<Guid>? FieldIds { get; set; }
    }
}
