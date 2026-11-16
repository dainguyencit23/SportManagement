using SportManagement.DTOs.BookingServices.Responses;
using SportManagement.DTOs.BookingSlots.Responses;
using SportManagement.DTOs.Payments.Responses;

namespace SportManagement.DTOs.Bookings.Responses
{
    public class BookingDetailDto : BookingResponseDto
    {
        public List<BookingSlotDto> BookingSlots { get; set; } = new();
        public List<BookingServiceDto> BookingServices { get; set; } = new();
        public List<PaymentResponseDto> Payments { get; set; } = new();
    }
}

