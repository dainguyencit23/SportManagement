using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Common.Requests;
public class OptionalReasonRequestDto
{
    [StringLength(500)]
    public string? Reason { get; set; }
}
