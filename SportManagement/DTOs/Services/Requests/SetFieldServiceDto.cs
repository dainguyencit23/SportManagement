using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Services
{
    public class SetFieldServicesDto
    {
        [Required]
        public List<Guid> ServiceIds { get; set; } = new();
    }
}
