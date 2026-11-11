using SportManagement.Models;
using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.SportCenters
{
    public class CreateSportCenterDto
    {
        [Required(ErrorMessage = "Center name is required")]
        public string CenterName { get; set; }
        [Required(ErrorMessage = "Address is required")]
        public string Address { get; set; }
        public string? Description { get; set; }
        public SportCenterStatus Status { get; set; } = SportCenterStatus.Active;

    }
}
