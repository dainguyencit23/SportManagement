using SportManagement.Models;

namespace SportManagement.Repositories.Interfaces
{
    public interface IFieldRepository
    {
        Task<Fields?> GetByIdAsync(Guid id);
        Task<(IEnumerable<Fields> Items, int TotalCount)> GetActiveBySportCenterIdAsync(Guid sportCenterId, int pageNumber, int pageSize);
        Task<(IEnumerable<Fields> Items, int TotalCount)> GetActiveAsync(int pageNumber, int pageSize);
        Task AddAsync(Fields field);
        Task UpdateAsync(Fields field);
    }
}
