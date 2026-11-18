using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SportManagement.Models
{
    public class RecoveryOptionSlots
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();
        [Required]
        public Guid RecoveryOptionId { get; set; }
        [ForeignKey(nameof(RecoveryOptionId))]
        public virtual RecoveryOptions? RecoveryOption { get; set; }
        [Required]
        public Guid SlotId { get; set; }
        [ForeignKey(nameof(SlotId))]
        public virtual TimeSlots? Slot { get; set; }
    }
}
