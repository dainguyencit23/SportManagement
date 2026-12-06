using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Bookings.Requests
{
    public class CreateBookingDto
    {
        [Required]
        public Guid FieldId { get; set; }
        public DateOnly? BookingDate { get; set; }
        public List<Guid> TimeSlotIds { get; set; } = new();
        public List<Guid> ServiceIds { get; set; } = new();
        public List<BookingServiceItemDto>? Services { get; set; }
    }

    public class BookingServiceItemDto
    {
        [Required]
        public Guid ServiceId { get; set; }
        [Range(1, 50, ErrorMessage = "Quantity must be between 1 and 50.")]
        public int Quantity { get; set; } = 1;
    }
}
