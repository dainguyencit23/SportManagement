using SportManagement.Models;
using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Services
{
    public class CreateServiceDto
    {
        [Required(ErrorMessage = "Service name is required")]
        public string ServiceName { get; set; } = string.Empty;
        [Required(ErrorMessage = "Price is required")]
        public double Price { get; set; } = 0.0;
        public string? Type { get; set; }
        public string? Description { get; set; }
        public ServiceStatus Status { get; set; } = ServiceStatus.Active;
    }
}
