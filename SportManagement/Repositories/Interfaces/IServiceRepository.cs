using SportManagement.Models;

using ServiceModel = SportManagement.Models.Services;

namespace SportManagement.Repositories.Interfaces
{
    public interface IServiceRepository
    {
        // RULE: Includes the field links so ownership and links can be read and updated.
        Task<ServiceModel?> GetByIdAsync(Guid id);
        // ADDED: Bulk-load services without tracking for pricing calculations.
        Task<IEnumerable<ServiceModel>> GetByIdsAsync(IEnumerable<Guid> ids);
        Task<(IEnumerable<ServiceModel> Items, int TotalCount)> GetActiveAsync(int pageNumber, int pageSize, Guid? sportCenterId = null);
        Task<IEnumerable<ServiceModel>> GetListAsync(ServiceStatus? status = null, string? keyword = null, Guid? sportCenterId = null);
        // ADDED: Services of one sport center (any status), with their field links.
        Task<IEnumerable<ServiceModel>> GetByCenterAsync(Guid sportCenterId);
        // ADDED: Active services linked to a field.
        Task<IEnumerable<ServiceModel>> GetActiveForFieldAsync(Guid fieldId);
        // ADDED: Of the given services, the ids linked to the field.
        Task<HashSet<Guid>> GetLinkedServiceIdsAsync(Guid fieldId, IEnumerable<Guid> serviceIds);
        // ADDED: Of the given fields, the ids that belong to the sport center (any status except Inactive).
        Task<HashSet<Guid>> GetFieldIdsInCenterAsync(Guid sportCenterId, IEnumerable<Guid> fieldIds);
        Task<bool> NameExistsAsync(Guid sportCenterId, string serviceName, Guid? excludeServiceId = null);
        Task<bool> IsUsedByBookingAsync(Guid serviceId);

        Task AddAsync(ServiceModel service);
        Task UpdateAsync(ServiceModel service);
        Task DeleteAsync(Guid id);
        // ADDED: Replace the fields a service is offered on, or the services a field offers.
        Task ReplaceServiceFieldsAsync(Guid serviceId, IEnumerable<Guid> fieldIds);
        Task ReplaceFieldServicesAsync(Guid fieldId, IEnumerable<Guid> serviceIds);
    }
}
