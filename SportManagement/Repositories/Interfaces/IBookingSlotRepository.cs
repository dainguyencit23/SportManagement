using SportManagement.Models;

namespace SportManagement.Repositories.Interfaces
{
    public interface IBookingSlotRepository
    {
        Task<IEnumerable<BookingSlots>> GetByBookingIdAsync(Guid bookingId);
        Task<IEnumerable<Guid>> GetBookedSlotIdsAsync(Guid fieldId, DateOnly bookingDate, IEnumerable<BookingStatus> statuses, Guid? excludedBookingId = null);
        Task<Dictionary<Guid, HashSet<Guid>>> GetBookedSlotIdsByFieldsAsync(
            IReadOnlyCollection<Guid> fieldIds, DateOnly bookingDate, IEnumerable<BookingStatus> statuses);
        Task<BookingSlots?> GetByIdAsync(Guid id);
        Task AddAsync(BookingSlots bookingSlot);
        Task AddRangeAsync(IEnumerable<BookingSlots> bookingSlots);
        Task DeleteAsync(Guid id);
    }
}
