
using SportManagement.Models;

using ServiceModel = SportManagement.Models.Services;

namespace SportManagement.Repositories.Interfaces
{
    public interface IServiceRepository
    {
        Task<ServiceModel?> GetByIdAsync(Guid id);
        // ADDED: Bulk-load services without tracking for pricing calculations.
        Task<IEnumerable<ServiceModel>> GetByIdsAsync(IEnumerable<Guid> ids);
        Task<(IEnumerable<ServiceModel> Items, int TotalCount)> GetActiveAsync(int pageNumber, int pageSize);
        Task<IEnumerable<ServiceModel>> GetListAsync(ServiceStatus? status = null,string? keyword = null);
        Task<bool> NameExistsAsync( string serviceName, Guid? excludeServiceId = null);
        Task<bool> IsUsedByBookingAsync(Guid serviceId);

        Task AddAsync(ServiceModel service);
        Task UpdateAsync(ServiceModel service);
        Task DeleteAsync(Guid id);
    }
}
