namespace SportManagement.DTOs.Bookings.Responses;

/// <summary>Read-only cancellation eligibility and refund information for a booking.</summary>
public sealed class BookingCancellationEligibilityDto
{
    /// <summary>Gets or sets whether the player may cancel the booking.</summary>
    public bool IsAllowed { get; set; }

    /// <summary>Gets or sets the reason cancellation is not allowed, when applicable.</summary>
    public string? Reason { get; set; }

    /// <summary>Gets or sets the policy refund percentage.</summary>
    public decimal RefundPercentage { get; set; }

    /// <summary>Gets or sets the whole-VND refund amount.</summary>
    public decimal RefundAmount { get; set; }

    /// <summary>Gets or sets whether the associated payment is supported for refunds.</summary>
    public bool IsRefundSupported { get; set; }
}
