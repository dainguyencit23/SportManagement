namespace SportManagement.DTOs.Bookings.Responses;

public sealed class BookingCancellationEligibilityDto
{
    public bool IsAllowed { get; set; }

    public string? Reason { get; set; }

    public decimal RefundPercentage { get; set; }

    public decimal RefundAmount { get; set; }

    public bool IsRefundSupported { get; set; }
}
