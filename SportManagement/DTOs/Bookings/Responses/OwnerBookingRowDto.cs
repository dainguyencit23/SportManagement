using SportManagement.DTOs.BookingSlots.Responses;
using SportManagement.Models;

namespace SportManagement.DTOs.Bookings.Responses
{
    // ADDED: One booking of the owner's sport centers, with the names the owner screens show.
    // RULE: The check-in code is left out; the owner gets it from the player at the desk.
    public class OwnerBookingRowDto
    {
        public Guid Id { get; set; }
        public DateOnly? BookingDate { get; set; }
        public BookingStatus Status { get; set; }
        public decimal TotalPrice { get; set; }
        public DateTime CreatedAt { get; set; }
        public Guid FieldId { get; set; }
        public string FieldName { get; set; } = string.Empty;
        public string FieldType { get; set; } = string.Empty;
        public Guid SportCenterId { get; set; }
        public string SportCenterName { get; set; } = string.Empty;
        public Guid PlayerId { get; set; }
        public string? PlayerName { get; set; }
        public string? PlayerPhone { get; set; }
        public List<BookingSlotDto> BookingSlots { get; set; } = new();
    }
}
