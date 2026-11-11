using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Authentication
{
    public class RegisterRequestDto
    {
        public string Name { get; set; } = string.Empty;
        [Required(ErrorMessage ="Email is required"), EmailAddress]
        public string Email { get; set; } = string.Empty;
        [Required(ErrorMessage ="Phone number is required")]
        public string PhoneNumber { get; set; } = string.Empty;
        [Required]
        public string Password { get; set; } = string.Empty;
        [Required]
        public string ConfirmPassword { get; set; } = string.Empty;
        [Required]
        public string Role { get; set; } = string.Empty;
    }
}
