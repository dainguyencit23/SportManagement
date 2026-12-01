namespace SportManagement.DTOs.Payments.Responses;

/// <summary>Represents one read-only payment or refund row in a user's transaction history.</summary>
public sealed class TransactionHistoryRowDto
{
    /// <summary>Gets or sets the transaction or refund row identifier.</summary>
    public Guid TransactionId { get; set; }

    /// <summary>Gets or sets the associated booking identifier.</summary>
    public Guid BookingId { get; set; }

    /// <summary>Gets or sets the payment identifier associated with this row.</summary>
    public Guid PaymentId { get; set; }

    /// <summary>Gets or sets whether this row represents a Payment or Refund.</summary>
    public string RowType { get; set; } = string.Empty;

    /// <summary>Gets or sets the whole-VND amount.</summary>
    public decimal Amount { get; set; }

    /// <summary>Gets or sets the numeric status value; interpret it together with RowType.</summary>
    public int Status { get; set; }

    /// <summary>Gets or sets the row creation time.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>Gets or sets the gateway transaction number, when present.</summary>
    public string? GatewayTransactionNo { get; set; }

    /// <summary>Gets or sets the gateway response code, when present.</summary>
    public string? GatewayResponseCode { get; set; }
}
