using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Authentication.Requests
{
    public class VerifyPasscodeRequestDto
    {
        [Required, EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        public string Passcode { get; set; } = string.Empty;
    }
}
