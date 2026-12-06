using SportManagement.Models;

namespace SportManagement.Repositories.Interfaces
{
    public interface IHoldSlotRepository
    {
        Task<HoldSlot?> GetByIdAsync(Guid id);
        // ADDED: Provides a no-tracking hold lookup for read-only service operations.
        /// <summary>Gets a hold and its slot details without tracking.</summary>
        Task<HoldSlot?> GetByIdNoTrackingAsync(Guid id);
        Task<IEnumerable<HoldSlot>> GetActiveByUserIdAsync(Guid userId, DateTime currentTime);
        Task<IEnumerable<HoldSlot>> GetActiveByFieldAndDateAsync(Guid fieldId, DateOnly bookingDate, DateTime currentTime);
        Task<bool> HasActiveHoldAsync(Guid fieldId, Guid timeSlotId, DateOnly bookingDate, DateTime currentTime);
        Task<Dictionary<Guid, HashSet<Guid>>> GetActiveHeldSlotIdsByFieldsAsync(
            IReadOnlyCollection<Guid> fieldIds, DateOnly bookingDate, DateTime currentTime);
        Task<IEnumerable<HoldSlot>> GetExpiredAsync(DateTime currentTime);
        Task AddAsync(HoldSlot holdSlot);
        Task UpdateAsync(HoldSlot holdSlot);
    }
}
