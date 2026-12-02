using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Common.Requests;

// ADDED: Request body for the owner check-in endpoint.
/// <summary>The check-in code the player shows at the sport center.</summary>
public class CheckInRequestDto
{
    [Required(ErrorMessage = "Check-in code is required")]
    [StringLength(50)]
    public string CheckInCode { get; set; } = string.Empty;
}
