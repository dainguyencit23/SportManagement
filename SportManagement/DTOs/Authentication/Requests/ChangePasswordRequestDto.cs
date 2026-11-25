using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Authentication.Requests
{
    public class ChangePasswordRequestDto
    {
        private const int PasswordMax = 128;

        [Required]
        [StringLength(PasswordMax)]
        public string CurrentPassword { get; set; } = string.Empty;

        [Required]
        [StringLength(PasswordMax)]
        public string NewPassword { get; set; } = string.Empty;

        [Required]
        [Compare(nameof(NewPassword), ErrorMessage = "New password and confirmation do not match.")]
        public string ConfirmNewPassword { get; set; } = string.Empty;
    }
}