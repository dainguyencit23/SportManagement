using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Authentication.Requests
{
    public class ForgotPasswordRequestDto
    {
        [Required(ErrorMessage = "Email is required"), EmailAddress]
        public string Email { get; set; } = string.Empty;
    }
}
