using SportManagement.Models;

namespace SportManagement.Repositories.Interfaces
{
    public interface IBookingRecoveryRepository
    {
        Task<BookingRecoveries?> GetByIdAsync(Guid id);
        Task<BookingRecoveries?> GetByBookingIdAsync(Guid bookingId);
        Task<RecoveryOptions?> GetOptionByIdNoTrackingAsync(Guid optionId);
        Task<bool> HasActiveRecoveryAsync(Guid bookingId);
        Task<IEnumerable<BookingRecoveries>> GetExpiredAsync(DateTime currentTime);
        Task AddAsync(BookingRecoveries recovery);
        Task UpdateAsync(BookingRecoveries recovery);
    }
}
