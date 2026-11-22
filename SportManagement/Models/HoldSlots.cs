using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SportManagement.Models
{
    public enum HoldSlotStatus
    {
        Active = 1,
        Confirmed = 2,
        Released = 3,
        Expired = 4
    }

    public class HoldSlot
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();
        [Required]
        public Guid UserId { get; set; }
        [ForeignKey(nameof(UserId))]
        public virtual Users? User { get; set; }
        [Required]
        public Guid FieldId { get; set; }
        [ForeignKey(nameof(FieldId))]
        public virtual Fields? Field { get; set; }
        public virtual ICollection<HoldSlotDetail> TimeSlots { get; set; } = new List<HoldSlotDetail>();
        [Required]
        public DateOnly BookingDate { get; set; }
        [Required]
        public DateTime ExpiresAt { get; set; }
        [Required]
        public HoldSlotStatus Status { get; set; } = HoldSlotStatus.Active;
        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
