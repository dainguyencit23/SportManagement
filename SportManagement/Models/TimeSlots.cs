using System.ComponentModel.DataAnnotations;

namespace SportManagement.Models
{
    public class TimeSlots
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();
        public TimeOnly? StartTime { get; set; }
        public TimeOnly? EndTime { get; set; }
        public virtual ICollection<BookingSlots> BookingSlots { get; set; } = new List<BookingSlots>();
        public virtual ICollection<HoldSlotDetail> HoldSlotDetails { get; set; } = new List<HoldSlotDetail>();
        public virtual ICollection<RecoveryOptionSlots> RecoveryOptionSlots { get; set; } = new List<RecoveryOptionSlots>();
    }
}
