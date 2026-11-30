using SportManagement.DTOs.Availability.Responses;

namespace SportManagement.Services.Interfaces
{
    /// <remarks>
    /// "Today" and slot-start checks use server local time; the server time zone is assumed to match the sport center's.
    /// HoldSlot.ExpiresAt is expected to be stored in UTC.
    /// </remarks>
    public interface IAvailabilityService
    {
        /// <summary>Gets all time slots and their availability for an active field.</summary>
        Task<FieldAvailabilityDto?> GetFieldAvailabilityAsync(Guid fieldId, DateTime bookingDate);

        /// <summary>Gets availability for active fields at an active sport center.</summary>
        /// <param name="fieldType">Optional field type filter; comparison ignores surrounding whitespace and case.</param>
        Task<IEnumerable<FieldAvailabilityDto>> GetCenterAvailabilityAsync(
            Guid sportCenterId,
            DateTime bookingDate,
            string? fieldType = null);

        /// <summary>Gets available time-slot IDs for an active field.</summary>
        Task<IEnumerable<Guid>> GetAvailableSlotIdsAsync(Guid fieldId, DateTime bookingDate);

        /// <summary>Returns whether every requested slot is available.</summary>
        /// <param name="excludeHoldUserId">An optional user whose active holds should not block these slots.</param>
        Task<bool> AreSlotsAvailableAsync(
            Guid fieldId,
            DateTime bookingDate,
            IEnumerable<Guid> slotIds,
            Guid? excludeHoldUserId = null);

        /// <summary>Validates that every requested slot is available for booking.</summary>
        /// <remarks>
        /// This check is advisory and read-only; final double-booking protection is the Serializable transaction and
        /// conflict re-check in BookingSlotService.AddSlotsAsync.
        /// </remarks>
        /// <param name="excludeHoldUserId">An optional user whose active holds should not block these slots.</param>
        Task ValidateAvailabilityForBookingAsync(
            Guid fieldId,
            DateTime bookingDate,
            IEnumerable<Guid> slotIds,
            Guid? excludeHoldUserId = null);
    }
}
