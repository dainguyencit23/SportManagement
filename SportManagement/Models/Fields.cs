using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SportManagement.Models
{
    public enum FieldStatus
    {
        Active = 1,
        Inactive = 2,
        Maintenance = 3,
        Closed = 4
    }
    public class Fields
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();
        [Required]
        public Guid SportCenterId { get; set; }
        [ForeignKey(nameof(SportCenterId))]
        public virtual SportCenters? SportCenter { get; set; }
        [Required(ErrorMessage = "Field name is required")]
        public string FieldName { get; set; } = string.Empty;
        [Required(ErrorMessage = "Field type is required")]
        public string FieldType { get; set; } = string.Empty;
        [Column(TypeName = "decimal(15,2)")]
        public decimal? PricePerSlot { get; set; } = 0;
        public FieldStatus Status { get; set; } = FieldStatus.Active;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public virtual ICollection<Bookings> Bookings { get; set; } = new List<Bookings>();
        public virtual ICollection<RecoveryOptions> RecoveryOptions { get; set; } = new List<RecoveryOptions>();
        public virtual ICollection<HoldSlot> HoldSlots { get; set; } = new List<HoldSlot>();
        // ADDED: Add-on services of the field's center that this field offers.
        public virtual ICollection<FieldServices> FieldServices { get; set; } = new List<FieldServices>();
    }
}
