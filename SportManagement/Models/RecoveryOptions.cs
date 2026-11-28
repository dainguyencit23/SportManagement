using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SportManagement.Models
{
    public enum RecoveryOptionStatus
    {
        Available = 1,
        Selected = 2,
        Rejected = 3,
        Expired = 4,
        Unavailable = 5
    }

    public class RecoveryOptions
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();
        [Required]
        public Guid RecoveryId { get; set; }
        [ForeignKey(nameof(RecoveryId))]
        public virtual BookingRecoveries? Recovery { get; set; }
        [Required]
        public Guid FieldId { get; set; }
        [ForeignKey(nameof(FieldId))]
        public virtual Fields? Field { get; set; }
        public DateOnly? BookingDate { get; set; }
        [Column(TypeName = "decimal(15,2)")]
        public decimal? Price { get; set; } = 0;
        [Column(TypeName = "decimal(15,2)")]
        public decimal? PriceDifference { get; set; } = 0;
        public int? Score { get; set; }
        public RecoveryOptionStatus? Status { get; set; } = RecoveryOptionStatus.Available;
        public DateTime? CreatedAt { get; set; } = DateTime.UtcNow;
        public virtual ICollection<RecoveryOptionSlots> RecoveryOptionSlots { get; set; } = new List<RecoveryOptionSlots>();
    }
}
