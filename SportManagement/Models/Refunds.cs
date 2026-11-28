using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SportManagement.Models
{
    public enum RefundStatus
    {
        Pending = 1,
        Processing = 2,
        Succeeded = 3,
        Failed = 4
    }

    public class Refund
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();
        [Required]
        public Guid PaymentId { get; set; }
        [ForeignKey(nameof(PaymentId))]
        public virtual Payments? Payment { get; set; }
        [Required]
        public decimal Amount { get; set; }

        [StringLength(500)]
        public string? Reason { get; set; }
        [Required]
        public RefundStatus Status { get; set; } = RefundStatus.Pending;
        public DateTime? RefundedAt { get; set; }
        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
