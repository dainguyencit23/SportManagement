using SportManagement.DTOs.Availability.Responses;

namespace SportManagement.Services.Interfaces
{
    public interface IAvailabilityService
    {
        Task<FieldAvailabilityDto?> GetFieldAvailabilityAsync(Guid fieldId, DateTime bookingDate);
        Task<IEnumerable<FieldAvailabilityDto>> GetCenterAvailabilityAsync(Guid sportCenterId, DateTime bookingDate, string? fieldType = null);
        Task<IEnumerable<Guid>> GetAvailableSlotIdsAsync(Guid fieldId, DateTime bookingDate);
        Task<bool> AreSlotsAvailableAsync(Guid fieldId, DateTime bookingDate, IEnumerable<Guid> slotIds, Guid? excludeHoldUserId = null);
        Task ValidateAvailabilityForBookingAsync(Guid fieldId, DateTime bookingDate, IEnumerable<Guid> slotIds, Guid? excludeHoldUserId = null);
        Task EnsureConsecutiveSlotsAsync(IEnumerable<Guid> slotIds);
    }
}
