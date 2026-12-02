namespace SportManagement.DTOs.Refunds.Responses;

/// <summary>Read-only cancellation refund quote for a booking.</summary>
public sealed class CancellationRefundQuoteDto
{
    /// <summary>Gets or sets the booking identifier.</summary>
    public Guid BookingId { get; set; }

    /// <summary>Gets or sets the successful payment identifier, when one exists.</summary>
    public Guid? PaymentId { get; set; }

    /// <summary>Gets or sets successful payments less all non-rejected refunds.</summary>
    public decimal NetPaid { get; set; }

    /// <summary>Gets or sets the configured player-cancellation refund percentage.</summary>
    public decimal RefundPercentage { get; set; }

    /// <summary>Gets or sets the whole-VND refund amount, rounded down and capped by NetPaid.</summary>
    public decimal RefundAmount { get; set; }

    /// <summary>Gets or sets whether the payment is supported by the refund gateway.</summary>
    public bool IsSupported { get; set; }

    /// <summary>Gets or sets the explanation when a refund is unsupported or zero.</summary>
    public string? Message { get; set; }
}
