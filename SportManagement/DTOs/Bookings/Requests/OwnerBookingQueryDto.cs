using SportManagement.DTOs.Page;
using SportManagement.Models;

namespace SportManagement.DTOs.Bookings.Requests
{
    public class OwnerBookingQueryDto : PaginationParams
    {
        public Guid? SportCenterId { get; set; }
        public Guid? FieldId { get; set; }
        public DateOnly? Date { get; set; }
        public BookingStatus? Status { get; set; }
    }
}
