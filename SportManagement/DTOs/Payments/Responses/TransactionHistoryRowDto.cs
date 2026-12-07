namespace SportManagement.DTOs.Payments.Responses;

public sealed class TransactionHistoryRowDto
{
    public Guid TransactionId { get; set; }
    public Guid BookingId { get; set; }
    public Guid PaymentId { get; set; }
    public string RowType { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public int Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? GatewayTransactionNo { get; set; }
    public string? GatewayResponseCode { get; set; }
}
