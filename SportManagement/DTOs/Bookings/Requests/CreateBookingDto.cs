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
    }
}

