using SportManagement.Models;

namespace SportManagement.DTOs.Payments.Responses
{
    public class PaymentResponseDto
    {
        public Guid Id { get; set; }
        public Guid BookingId { get; set; }
        public decimal Amount { get; set; }
        public PaymentMethod? PaymentMethod { get; set; }
        public PaymentStatus Status { get; set; }
        public DateTime? PaidAt { get; set; }
        public DateTime CreatedAt { get; set; }
        // ADDED: Expiration and gateway metadata.
        public DateTime? ExpiresAt { get; set; }
        public string? GatewayTransactionNo { get; set; }
        public string? GatewayResponseCode { get; set; }
        public Guid? RecoveryOptionId { get; set; }
    }
}

