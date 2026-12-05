using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Services
{
    // ADDED: The full list of services (of the field's center) that a field offers.
    public class SetFieldServicesDto
    {
        [Required]
        public List<Guid> ServiceIds { get; set; } = new();
    }
}
