using SportManagement.DTOs.Availability.Responses;

namespace SportManagement.Services.Interfaces
{
    public interface ITimeSlotService
    {
        Task<AvailableSlotDto?> GetByIdAsync(Guid slotId);
        Task<IEnumerable<AvailableSlotDto>> GetAllAsync();
        Task<IEnumerable<AvailableSlotDto>> GetByTimeRangeAsync(TimeOnly startTime, TimeOnly endTime);

        Task ValidateSlotIdsAsync(IEnumerable<Guid> slotIds);
        Task<bool> IsContinuousAsync(IEnumerable<Guid> slotIds);
        Task<bool> IsValidBookingTimeAsync(IEnumerable<Guid> slotIds, DateOnly bookingDate);
    }
}