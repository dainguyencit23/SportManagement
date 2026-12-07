using SportManagement.Models;
namespace SportManagement.Repositories.Interfaces
{
    public interface IBookingRecoveryRepository
    {
        Task<BookingRecoveries?> GetByIdAsync(Guid id);
        Task<BookingRecoveries?> GetByBookingIdAsync(Guid bookingId);
        Task<RecoveryOptions?> GetOptionByIdNoTrackingAsync(Guid optionId);
        Task<bool> HasActiveRecoveryAsync(Guid bookingId);
        Task<IReadOnlyList<BookingRecoveries>> GetByStatusAsync(BookingRecoveryStatus status, int take);
        Task<IEnumerable<BookingRecoveries>> GetExpiredAsync(DateTime currentTime);
        Task AddAsync(BookingRecoveries recovery);
        Task UpdateAsync(BookingRecoveries recovery);
        Task<bool> TryTransitionAsync(Guid recoveryId, IReadOnlyCollection<BookingRecoveryStatus> from, BookingRecoveryStatus to, DateTime? resolvedAt, DateTime? expiresAtOnOrBefore = null, DateTime? notExpiredAt = null);
        Task<int> SetOptionsStatusAsync(Guid recoveryId, RecoveryOptionStatus from, RecoveryOptionStatus to);
        Task<bool> TrySelectOptionAsync(Guid recoveryId, Guid optionId);
        Task RejectOtherOptionsAsync(Guid recoveryId, Guid selectedOptionId);
        Task<IReadOnlyList<BookingRecoveries>> GetResolvedSinceAsync(DateTime sinceUtc, IReadOnlyCollection<BookingRecoveryStatus> statuses);
        Task<bool> HasUnresolvedPaymentsAsync(Guid recoveryId);
        Task<bool> MarkOptionUnavailableAsync(Guid optionId);
    }
}
