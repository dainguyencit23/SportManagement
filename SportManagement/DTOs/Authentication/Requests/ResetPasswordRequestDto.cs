using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Authentication.Requests
{
    public class ResetPasswordRequestDto
    {
        [Required]
        public string ResetToken { get; set; } = string.Empty;

        [Required]
        [StringLength(128)]
        public string NewPassword { get; set; } = string.Empty;
    }
}