using System.ComponentModel.DataAnnotations;

namespace SportManagement.Models
{
    public class Roles
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();
        [Required(ErrorMessage = "Role name is required")]
        public string RoleName { get; set; } = string.Empty;
        public virtual ICollection<UserRoles> UserRoles { get; set; } = new List<UserRoles>();
    }
}
