using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SportManagement.Models
{
    public enum PaymentStatus
    {
        Pending = 1,
        Processing = 2,
        Succeeded = 3,
        Failed = 4,
        Cancelled = 5,
        // ASSUMPTION: no longer used. Refund state lives in Refunds.Status.
        RefundPending = 6,
        Refunded = 7,
        RefundFailed = 8,
        // ADDED: Payment expiration state.
        Expired = 9
    }

    public enum PaymentMethod
    {
        Cash = 1,
        BankTransfer = 2,
        // ADDED: VNPay payment method.
        VNPay = 3
    }

    public class Payments
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();
        [Required]
        public Guid BookingId { get; set; }
        public Guid? RecoveryOptionId { get; set; }
        public bool RecoveryHandled { get; set; }
        [ForeignKey(nameof(BookingId))]
        public virtual Bookings? Booking { get; set; }
        public virtual ICollection<Refund> Refunds { get; set; } = new List<Refund>();
        [Column(TypeName = "decimal(15,2)")]
        public decimal Amount { get; set; }
        public PaymentMethod? PaymentMethod { get; set; }
        public PaymentStatus Status { get; set; } = PaymentStatus.Pending;

        public DateTime? PaidAt { get; set; }
        // ADDED: Expiration and gateway metadata.
        public DateTime? ExpiresAt { get; set; }
        [StringLength(100)]
        public string? GatewayTransactionNo { get; set; }
        [StringLength(20)]
        public string? GatewayResponseCode { get; set; }
        public DateTime? CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
