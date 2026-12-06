using System.ComponentModel.DataAnnotations;
using SportManagement.Models;

namespace SportManagement.DTOs.Common.Requests;

public class SetUserStatusRequestDto
{
    [Required(ErrorMessage = "Status is required")]
    [EnumDataType(typeof(UserStatus))]
    public UserStatus? Status { get; set; }

    [StringLength(500)]
    public string? Reason { get; set; }
}
