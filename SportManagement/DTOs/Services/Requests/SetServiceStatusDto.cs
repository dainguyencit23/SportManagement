using System.ComponentModel.DataAnnotations;
using SportManagement.Models;

namespace SportManagement.DTOs.Services
{
    public class SetServiceStatusDto
    {
        [Required(ErrorMessage = "Status is required")]
        [EnumDataType(typeof(ServiceStatus))]
        public ServiceStatus? Status { get; set; }
    }
}
