using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.SportCenters
{
    public class CreateSportCenterDto
    {
        [Required(ErrorMessage = "Center name is required")]
        public string CenterName { get; set; } = string.Empty;
        [Required(ErrorMessage = "Address is required")]
        public string Address { get; set; } = string.Empty;
        public string? Description { get; set; }
        [Required(ErrorMessage = "Ward is required")]
        [StringLength(5, MinimumLength = 5, ErrorMessage = "WardCode must have 5 digits")]
        public string WardCode { get; set; } = string.Empty;

    }
}
