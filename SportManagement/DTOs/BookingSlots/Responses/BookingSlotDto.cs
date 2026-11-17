namespace SportManagement.DTOs.BookingSlots.Responses
{
    public class BookingSlotDto
    {
        public Guid Id { get; set; }
        public Guid BookingId { get; set; }
        public Guid SlotId { get; set; }
        public TimeOnly? StartTime { get; set; }
        public TimeOnly? EndTime { get; set; }
    }
}

