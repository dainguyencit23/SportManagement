using System.ComponentModel.DataAnnotations;
using SportManagement.Models;

namespace SportManagement.DTOs.Common.Requests;

// ADDED: Request body for the admin endpoint that approves, suspends or deactivates a user.
/// <summary>The new user status and an optional reason (used when rejecting an owner).</summary>
public class SetUserStatusRequestDto
{
    [Required(ErrorMessage = "Status is required")]
    [EnumDataType(typeof(UserStatus))]
    public UserStatus? Status { get; set; }

    [StringLength(500)]
    public string? Reason { get; set; }
}
