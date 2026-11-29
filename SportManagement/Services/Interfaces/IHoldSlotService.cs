using SportManagement.DTOs.HoldSlots.Requests;
using SportManagement.DTOs.HoldSlots.Responses;

namespace SportManagement.Services.Interfaces
{
    /// <summary>Creates and manages temporary holds for selected field time slots.</summary>
    public interface IHoldSlotService
    {
        /// <summary>Creates a hold with UTC expiry based on HoldSlot:DurationMinutes (Figure 21).</summary>
        /// <remarks>Requires Serializable isolation and rejects an active repeat hold.</remarks>
        Task<HoldSlotResponseDto> CreateAsync(Guid userId, HoldSlotRequestDto request);

        /// <summary>Gets a hold by ID without checking whether the caller may access it.</summary>
        /// <remarks>Callers are responsible for authorization because this method has no requester ID.</remarks>
        Task<HoldSlotResponseDto?> GetByIdAsync(Guid holdSlotId);

        /// <summary>Gets the user's active, unexpired holds in deterministic order.</summary>
        Task<IEnumerable<HoldSlotResponseDto>> GetActiveByUserAsync(Guid userId);

        /// <summary>Checks whether any user has an active, unexpired hold on the slot for the calendar date (Figure 20).</summary>
        Task<bool> IsSlotHeldAsync(Guid fieldId, Guid slotId, DateTime bookingDate);

        /// <summary>Releases an Active hold owned by the user.</summary>
        /// <remarks>Released and Expired are idempotent no-ops; Confirmed throws. Does not open a transaction.</remarks>
        Task ReleaseAsync(Guid holdSlotId, Guid userId);

        /// <summary>Marks overdue active holds as expired (Figure 28).</summary>
        /// <remarks>currentTime must be UTC; this method does not open a transaction.</remarks>
        Task ReleaseExpiredAsync(DateTime currentTime);

        /// <summary>Validates that the hold exists, belongs to the user, and remains active.</summary>
        /// <remarks>Read-only and does not open a transaction; expiry is checked against UTC now.</remarks>
        Task ValidateOwnershipAsync(Guid holdSlotId, Guid userId);
    }
}
