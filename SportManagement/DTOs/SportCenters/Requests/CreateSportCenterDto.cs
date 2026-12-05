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
        /// <summary>Official 5-digit ward code chosen from GET /api/provinces/{code}/wards; the province comes from the ward.</summary>
        [Required(ErrorMessage = "Ward is required")]
        [StringLength(5, MinimumLength = 5, ErrorMessage = "WardCode must have 5 digits")]
        public string WardCode { get; set; } = string.Empty;

    }
}
