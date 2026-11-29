using SportManagement.DTOs.BookingSlots.Responses;

namespace SportManagement.Services.Interfaces
{
    public interface IBookingSlotService
    {
        /// <summary>Gets the slots for a booking, returning an empty collection if the booking does not exist.</summary>
        /// <remarks>No authorization or ownership check is performed; callers must verify access first.</remarks>
        Task<IEnumerable<BookingSlotDto>> GetByBookingIdAsync(Guid bookingId);
        Task<IEnumerable<Guid>> GetBookedSlotIdsAsync(Guid fieldId, DateTime bookingDate);

        /// <summary>Adds slots to a Pending booking and rejects ambient transactions that are not Serializable.</summary>
        /// <remarks>
        /// When joining an existing transaction, this service inherits its isolation level; callers must use Serializable
        /// isolation to protect the conflict check. With MARS enabled, savepoints are unavailable, so an exception may
        /// roll back the caller's whole transaction; callers must not catch the exception and continue using it.
        /// Concurrent requests under Serializable may encounter a deadlock or serialization error (SQL error 1205);
        /// callers should handle this as the slot having just been taken.
        /// </remarks>
        Task AddSlotsAsync(Guid bookingId, IEnumerable<Guid> slotIds);

        /// <summary>Removes a slot from a Pending booking without removing its last remaining slot, rejecting non-Serializable ambient transactions.</summary>
        /// <remarks>
        /// When joining an existing transaction, this service inherits its isolation level; callers must use Serializable
        /// isolation to protect concurrent updates. With MARS enabled, savepoints are unavailable, so an exception may
        /// roll back the caller's whole transaction; callers must not catch the exception and continue using it.
        /// Concurrent requests under Serializable may encounter a deadlock or serialization error (SQL error 1205);
        /// callers should handle this as the slot having just been taken.
        /// </remarks>
        Task RemoveSlotAsync(Guid bookingId, Guid slotId);
    }
}