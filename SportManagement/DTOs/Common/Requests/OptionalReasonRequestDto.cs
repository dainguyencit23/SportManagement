using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Common.Requests;

// ADDED: Request body for endpoints where the reason may be left out.
/// <summary>An optional reason of up to 500 characters.</summary>
public class OptionalReasonRequestDto
{
    [StringLength(500)]
    public string? Reason { get; set; }
}
