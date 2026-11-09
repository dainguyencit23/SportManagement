using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SportManagement.Models
{
    public class UserRoles
    {
        [Key]
        public Guid UserId { get; set; }
        [ForeignKey(nameof(UserId))]
        public virtual Users? User { get; set; }
        [Key]
        public Guid RoleId { get; set; }
        [ForeignKey(nameof(RoleId))]
        public virtual Roles? Role { get; set; }
    }
}
