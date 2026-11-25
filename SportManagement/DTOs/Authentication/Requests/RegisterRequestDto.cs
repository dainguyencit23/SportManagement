using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Authentication
{
    public class RegisterRequestDto
    {
        [StringLength(255)]
        public string Name { get; set; } = string.Empty;
        [Required(ErrorMessage = "Email is required"), EmailAddress]
        public string Email { get; set; } = string.Empty;
        [StringLength(20)]
        public string? PhoneNumber { get; set; } = string.Empty;
        [Required]
        [StringLength(128)]
        public string Password { get; set; } = string.Empty;
        [Required]
        [StringLength(128)]
        public string ConfirmPassword { get; set; } = string.Empty;
        [Required]
        public string Role { get; set; } = string.Empty;
    }
}