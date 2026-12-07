using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Users
{
    public class UpdateUserDto
    {
        [Required]
        public string Name { get; set; } = string.Empty;
        public string? PhoneNumber { get; set; }
        public string? AvatarUrl { get; set; }

    }
}
