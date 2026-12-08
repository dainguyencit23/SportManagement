namespace SportManagement.DTOs.Refunds.Responses;

public sealed class CancellationRefundQuoteDto
{
    public Guid BookingId { get; set; }
    public Guid? PaymentId { get; set; }
    public decimal NetPaid { get; set; }
    public decimal RefundPercentage { get; set; }
    public decimal RefundAmount { get; set; }
    public bool IsSupported { get; set; }
    public string? Message { get; set; }
}
