namespace SportManagement.DTOs.Bookings.Requests;

public sealed class BookingServiceSelectionDto
{
    public Guid ServiceId { get; set; }
    public int Quantity { get; set; } = 1;
}
