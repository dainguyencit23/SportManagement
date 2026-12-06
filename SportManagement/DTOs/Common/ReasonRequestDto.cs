using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Common.Requests;
public class ReasonRequestDto
{
    [Required(ErrorMessage = "Reason is required")]
    [StringLength(500, MinimumLength = 1)]
    public string Reason { get; set; } = string.Empty;
}
