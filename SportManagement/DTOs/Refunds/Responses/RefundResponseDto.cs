using SportManagement.Models;

namespace SportManagement.DTOs.Refunds.Responses
{
    public class RefundResponseDto
    {
        public Guid PaymentId { get; set; }
        public decimal Amount { get; set; }
        public RefundStatus Status { get; set; }
        public DateTime CreatedAt { get; set; }
        // ADDED: Gateway and owner review metadata.
        public string? GatewayTransactionNo { get; set; }
        public string? GatewayResponseCode { get; set; }
        public Guid? ReviewedBy { get; set; }
        public DateTime? ReviewedAt { get; set; }
        public string? RejectReason { get; set; }
        public string Message { get; set; } = string.Empty;
    }
}

