namespace SportManagement.DTOs.Refunds.Responses
{
    public class PendingRefundRequestDto
    {
        public Guid RefundId { get; set; }
        public Guid BookingId { get; set; }
        public Guid PaymentId { get; set; }
        public decimal Amount { get; set; }
        public string? Reason { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? PlayerName { get; set; }
        public DateOnly? BookingDate { get; set; }
        public SportManagement.Models.RefundStatus Status { get; set; }
        public string? GatewayResponseCode { get; set; }
    }
}
