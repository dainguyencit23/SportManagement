using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Users
{
    public class UpdateUserDto
    {
        public string Name { get; set; }
        [Required(ErrorMessage = "Phone number is required")]
        public string PhoneNumber { get; set; } = string.Empty;
        public string? AvatarUrl { get; set; }

    }
}
