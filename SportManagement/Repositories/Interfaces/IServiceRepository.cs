using SportManagement.Models;

namespace SportManagement.Repositories.Interfaces
{
    public interface IServiceRepository
    {
        Task<Services?> GetByIdAsync(Guid id);
        Task<(IEnumerable<Services> Items, int TotalCount)> GetActiveAsync(int pageNumber, int pageSize);
        Task AddAsync(Services service);
        Task UpdateAsync(Services service);
    }
}
