using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SportManagement.Models
{
    public enum RefundStatus
    {
        Pending = 1,
        Processing = 2,
        Succeeded = 3,
        Failed = 4,
        // ADDED: Owner review outcomes.
        Approved = 5,
        Rejected = 6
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

        [StringLength(200)]
        public string? IdempotencyKey { get; set; }
        [StringLength(500)]
        public string? Reason { get; set; }
        // ADDED: Gateway and owner review metadata.
        [StringLength(100)]
        public string? GatewayTransactionNo { get; set; }
        [StringLength(20)]
        public string? GatewayResponseCode { get; set; }
        public Guid? ReviewedBy { get; set; }
        [ForeignKey(nameof(ReviewedBy))]
        public virtual Users? Reviewer { get; set; }
        public DateTime? ReviewedAt { get; set; }
        [StringLength(500)]
        public string? RejectReason { get; set; }
        [Required]
        public RefundStatus Status { get; set; } = RefundStatus.Pending;
        public DateTime? RefundedAt { get; set; }
        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
