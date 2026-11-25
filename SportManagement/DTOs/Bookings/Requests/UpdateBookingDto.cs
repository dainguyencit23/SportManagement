namespace SportManagement.DTOs.Bookings.Requests
{
    public class UpdateBookingDto
    {
        public Guid? FieldId { get; set; }
        public DateOnly? BookingDate { get; set; }
        public List<Guid>? TimeSlotIds { get; set; }
        public string? CancellationReason { get; set; }
    }
}

