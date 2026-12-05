using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SportManagement.Models
{
    public enum SportCenterStatus
    {
        Active = 1,
        Inactive = 2,
        Suspended = 3,
        Closed = 4
    }

    public class SportCenters
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();
        [Required]
        public Guid OwnerId { get; set; }
        [ForeignKey(nameof(OwnerId))]
        public virtual Users? Owner { get; set; }
        [Required(ErrorMessage = "Center name is required")]
        public string CenterName { get; set; } = string.Empty;
        [Required(ErrorMessage = "Address is required")]
        public string Address { get; set; } = string.Empty;
        public string? Description { get; set; }
        /// <summary>Official ward code; the province comes from the ward. Null for centers created before locations existed.</summary>
        public string? WardCode { get; set; }
        public virtual Ward? Ward { get; set; }
        public SportCenterStatus Status { get; set; } = SportCenterStatus.Active;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public virtual ICollection<SportCenterImages> Images { get; set; } = new List<SportCenterImages>();
        public virtual ICollection<Fields> Fields { get; set; } = new List<Fields>();
        public virtual ICollection<Reviews> Reviews { get; set; } = new List<Reviews>();
        public virtual ICollection<FavoriteSportCenters> Favorites { get; set; } = new List<FavoriteSportCenters>();
    }
}
