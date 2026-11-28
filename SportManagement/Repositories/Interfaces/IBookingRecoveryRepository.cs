using SportManagement.Models;

namespace SportManagement.Repositories.Interfaces
{
    public interface IBookingRecoveryRepository
    {
        Task<BookingRecoveries?> GetByIdAsync(Guid id);
        Task<BookingRecoveries?> GetByBookingIdAsync(Guid bookingId);
        // ADDED: Read a recovery option and its parent booking ID without tracking for ownership validation.
        Task<RecoveryOptions?> GetOptionByIdNoTrackingAsync(Guid optionId);
        Task<bool> HasActiveRecoveryAsync(Guid bookingId);
        Task<IEnumerable<BookingRecoveries>> GetExpiredAsync(DateTime currentTime);
        Task AddAsync(BookingRecoveries recovery);
        Task UpdateAsync(BookingRecoveries recovery);
    }
}
