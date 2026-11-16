using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SportManagement.Models
{
    public class HoldSlotDetail
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();
        [Required]
        public Guid HoldSlotId { get; set; }
        [ForeignKey(nameof(HoldSlotId))]
        public virtual HoldSlot? HoldSlot { get; set; }
        [Required]
        public Guid TimeSlotId { get; set; }
        [ForeignKey(nameof(TimeSlotId))]
        public virtual TimeSlots? TimeSlot { get; set; }
    }
}
