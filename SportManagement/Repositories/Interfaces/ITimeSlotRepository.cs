using SportManagement.Models;

namespace SportManagement.Repositories.Interfaces
{
    public interface ITimeSlotRepository
    {
        Task<TimeSlots?> GetByIdAsync(Guid id);
        Task<IEnumerable<TimeSlots>> GetByIdsAsync(IEnumerable<Guid> ids);
        Task<IEnumerable<TimeSlots>> GetAllAsync();
    }
}
