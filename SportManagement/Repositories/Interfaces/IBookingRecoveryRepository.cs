using SportManagement.Models;

namespace SportManagement.Repositories.Interfaces
{
    public interface IBookingRecoveryRepository
    {
        Task<BookingRecoveries?> GetByIdAsync(Guid id);
        Task<BookingRecoveries?> GetByBookingIdAsync(Guid bookingId);
        Task<RecoveryOptions?> GetOptionByIdNoTrackingAsync(Guid optionId);
        Task<bool> HasActiveRecoveryAsync(Guid bookingId);
        // Recoveries in one status (oldest first), used by the job that reconciles Failed recoveries
        Task<IReadOnlyList<BookingRecoveries>> GetByStatusAsync(BookingRecoveryStatus status, int take);
        Task<IEnumerable<BookingRecoveries>> GetExpiredAsync(DateTime currentTime);
        Task AddAsync(BookingRecoveries recovery);
        Task UpdateAsync(BookingRecoveries recovery);

        // Conditional status change in a single UPDATE: only one of several concurrent requests wins.
        //  from: the current statuses allowed
        //  expiresAtOnOrBefore: change only when ExpiresAt <= this point (used on expiry)
        //  notExpiredAt: change only when ExpiresAt is null or ExpiresAt > this point (used when the player accepts)
        Task<bool> TryTransitionAsync(Guid recoveryId, IReadOnlyCollection<BookingRecoveryStatus> from,
            BookingRecoveryStatus to, DateTime? resolvedAt,
            DateTime? expiresAtOnOrBefore = null, DateTime? notExpiredAt = null);

        // Bulk-change the status of a recovery's options
        Task<int> SetOptionsStatusAsync(Guid recoveryId, RecoveryOptionStatus from, RecoveryOptionStatus to);
        // Claim an option with a conditional UPDATE: succeeds only if the option belongs to this recovery and is still Available
        Task<bool> TrySelectOptionAsync(Guid recoveryId, Guid optionId);
        // The recovery's other Available options -> Rejected
        Task RejectOtherOptionsAsync(Guid recoveryId, Guid selectedOptionId);
        // Recoveries closed (by status) with ResolvedAt on or after this point, with Booking; used to retry refunds
        Task<IReadOnlyList<BookingRecoveries>> GetResolvedSinceAsync(DateTime sinceUtc, IReadOnlyCollection<BookingRecoveryStatus> statuses);
        Task<bool> HasUnresolvedPaymentsAsync(Guid recoveryId);
        Task<bool> MarkOptionUnavailableAsync(Guid optionId);
    }
}
