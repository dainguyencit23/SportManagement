using SportManagement.DTOs.HoldSlots.Requests;
using SportManagement.DTOs.HoldSlots.Responses;

namespace SportManagement.Services.Interfaces
{
    public interface IHoldSlotService
    {
        Task<HoldSlotResponseDto> CreateAsync(Guid userId, HoldSlotRequestDto request);
        Task<HoldSlotResponseDto?> GetByIdAsync(Guid holdSlotId);
        Task<IEnumerable<HoldSlotResponseDto>> GetActiveByUserAsync(Guid userId);
        Task<bool> IsSlotHeldAsync(Guid fieldId, Guid slotId, DateTime bookingDate);
        Task ReleaseAsync(Guid holdSlotId, Guid userId);
        Task ConfirmAsync(Guid holdSlotId, Guid userId);
        Task ReleaseExpiredAsync(DateTime currentTime);
        Task ValidateOwnershipAsync(Guid holdSlotId, Guid userId);
    }
}
