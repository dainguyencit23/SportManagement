using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Authentication.Requests
{
    public class GoogleLoginRequestDto
    {
        [Required]
        public string IdToken { get; set; } = string.Empty;
    }
}
