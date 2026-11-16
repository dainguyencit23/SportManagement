using SportManagement.Models;

namespace SportManagement.Repositories.Interfaces
{
    public interface IBookingSlotRepository
    {
        Task<IEnumerable<BookingSlots>> GetByBookingIdAsync(Guid bookingId);
        Task<IEnumerable<Guid>> GetBookedSlotIdsAsync(Guid fieldId, DateTime bookingDate, IEnumerable<BookingStatus> statuses);
        Task<BookingSlots?> GetByIdAsync(Guid bookingId, Guid slotId);
        Task AddAsync(BookingSlots bookingSlot);
        Task AddRangeAsync(IEnumerable<BookingSlots> bookingSlots);
        Task DeleteAsync(Guid bookingId, Guid slotId);
    }
}
