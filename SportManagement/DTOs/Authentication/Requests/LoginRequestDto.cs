using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Authentication
{
    public class LoginRequestDto
    {
        [Required(ErrorMessage = "Email is required"), EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        public string Password { get; set; } = string.Empty;
    }
}
