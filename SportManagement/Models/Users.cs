using System.ComponentModel.DataAnnotations;

namespace SportManagement.Models
{
    public enum UserStatus
    {
        Active = 1,
        Inactive = 2,
        Suspended = 3,
        Deleted = 4,
        Pending = 5,
        Rejected = 6
    }

    public class Users
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();
        public string? Name { get; set; }
        [EmailAddress]
        [Required(ErrorMessage = "Email is required")]
        public string Email { get; set; } = string.Empty;
        public string? PhoneNumber { get; set; }
        public string? PasswordHash { get; set; }
        public string? AvatarUrl { get; set; }
        public UserStatus? Status { get; set; } = UserStatus.Active;
        public DateTime? CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }
        public string? RefreshTokenHash { get; set; }
        public DateTime? RefreshTokenExpiresAt { get; set; }
        public string? PreviousRefreshTokenHash { get; set; }
        public string? ResetCodeHash { get; set; }
        public DateTime? ResetCodeExpiresAt { get; set; }
        [Required]
        public int? ResetCodeAttempts { get; set; } = 0;
        public virtual ICollection<UserRoles> UserRoles { get; set; } = new List<UserRoles>();
        public virtual ICollection<SportCenters> SportCenters { get; set; } = new List<SportCenters>();
        public virtual ICollection<Bookings> Bookings { get; set; } = new List<Bookings>();
        public virtual ICollection<Reviews> Reviews { get; set; } = new List<Reviews>();
        public virtual ICollection<FavoriteSportCenters> FavoriteSportCenters { get; set; } = new List<FavoriteSportCenters>();
        public virtual ICollection<Notifications> Notifications { get; set; } = new List<Notifications>();
        public virtual ICollection<HoldSlot> HoldSlots { get; set; } = new List<HoldSlot>();
    }
}
