using SportManagement.Models;

namespace SportManagement.DTOs.Refunds.Responses
{
    public class RefundResponseDto
    {
        public Guid PaymentId { get; set; }
        public double Amount { get; set; }
        public RefundStatus Status { get; set; }
        public DateTime CreatedAt { get; set; }
        public string Message { get; set; } = string.Empty;
    }
}

