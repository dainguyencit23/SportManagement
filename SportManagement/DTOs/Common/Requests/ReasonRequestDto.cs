using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Common.Requests;

// ADDED: Request body for endpoints that only need a required reason (cancel, reject, close field...).
/// <summary>A required reason of 1-500 characters.</summary>
public class ReasonRequestDto
{
    [Required(ErrorMessage = "Reason is required")]
    [StringLength(500, MinimumLength = 1)]
    public string Reason { get; set; } = string.Empty;
}
