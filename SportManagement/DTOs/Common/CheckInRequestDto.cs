using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Common.Requests;

public class CheckInRequestDto
{
    [Required(ErrorMessage = "Check-in code is required")]
    [StringLength(50)]
    public string CheckInCode { get; set; } = string.Empty;
}
