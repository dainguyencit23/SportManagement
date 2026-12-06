using SportManagement.Models;

using ServiceModel = SportManagement.Models.Services;

namespace SportManagement.Repositories.Interfaces
{
    public interface IServiceRepository
    {
        Task<ServiceModel?> GetByIdAsync(Guid id);
        Task<IEnumerable<ServiceModel>> GetByIdsAsync(IEnumerable<Guid> ids);
        Task<(IEnumerable<ServiceModel> Items, int TotalCount)> GetActiveAsync(int pageNumber, int pageSize, Guid? sportCenterId = null);
        Task<IEnumerable<ServiceModel>> GetListAsync(ServiceStatus? status = null, string? keyword = null, Guid? sportCenterId = null);
        Task<IEnumerable<ServiceModel>> GetByCenterAsync(Guid sportCenterId);
        Task<IEnumerable<ServiceModel>> GetActiveForFieldAsync(Guid fieldId);
        Task<HashSet<Guid>> GetLinkedServiceIdsAsync(Guid fieldId, IEnumerable<Guid> serviceIds);
        Task<HashSet<Guid>> GetFieldIdsInCenterAsync(Guid sportCenterId, IEnumerable<Guid> fieldIds);
        Task<bool> NameExistsAsync(Guid sportCenterId, string serviceName, Guid? excludeServiceId = null);
        Task<bool> IsUsedByBookingAsync(Guid serviceId);
        Task AddAsync(ServiceModel service);
        Task UpdateAsync(ServiceModel service);
        Task DeleteAsync(Guid id);
        Task ReplaceServiceFieldsAsync(Guid serviceId, IEnumerable<Guid> fieldIds);
        Task ReplaceFieldServicesAsync(Guid fieldId, IEnumerable<Guid> serviceIds);
    }
}
