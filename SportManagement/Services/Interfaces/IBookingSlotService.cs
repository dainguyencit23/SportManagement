using SportManagement.DTOs.BookingSlots.Responses;
namespace SportManagement.Services.Interfaces
{
    public interface IBookingSlotService
    {
        Task<IEnumerable<BookingSlotDto>> GetByBookingIdAsync(Guid bookingId);
        Task<IEnumerable<Guid>> GetBookedSlotIdsAsync(Guid fieldId, DateTime bookingDate);
        Task AddSlotsAsync(Guid bookingId, IEnumerable<Guid> slotIds);
        Task RemoveSlotAsync(Guid bookingId, Guid slotId);
    }
}