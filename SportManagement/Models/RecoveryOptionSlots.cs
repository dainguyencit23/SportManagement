using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SportManagement.Models
{
    public class RecoveryOptionSlots
    {
        [Key]
        public Guid RecoveryOptionId { get; set; }
        [ForeignKey(nameof(RecoveryOptionId))]
        public virtual RecoveryOptions? RecoveryOption { get; set; }
        [Key]
        public Guid SlotId { get; set; }
        [ForeignKey(nameof(SlotId))]
        public virtual TimeSlots? Slot { get; set; }
    }
}
