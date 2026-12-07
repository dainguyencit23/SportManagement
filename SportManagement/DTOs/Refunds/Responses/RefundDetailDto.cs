using SportManagement.Models;

namespace SportManagement.DTOs.Refunds.Responses;

public sealed class RefundDetailDto
{
    public Guid RefundId { get; set; }
    public Guid BookingId { get; set; }
    public Guid PaymentId { get; set; }
    public decimal Amount { get; set; }
    public string? Reason { get; set; }
    public RefundStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? GatewayTransactionNo { get; set; }
    public string? GatewayResponseCode { get; set; }
    public Guid? ReviewedBy { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? RejectReason { get; set; }
    public DateTime? RefundedAt { get; set; }
}