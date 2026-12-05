using SportManagement.DTOs.Page;
using SportManagement.Models;

namespace SportManagement.DTOs.Bookings.Requests
{
    // ADDED: Filters for the owner booking list; every filter is optional.
    public class OwnerBookingQueryDto : PaginationParams
    {
        public Guid? SportCenterId { get; set; }
        public Guid? FieldId { get; set; }
        public DateOnly? Date { get; set; }
        public BookingStatus? Status { get; set; }
    }
}
