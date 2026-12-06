using SportManagement.DTOs.Page;
using SportManagement.DTOs.Services;
using SportManagement.Models;

namespace SportManagement.Services.Interfaces
{
    public enum ServiceRemovalResult
    {
        Deleted,
        Deactivated
    }
    public interface IServiceCatalogService
    {
        Task<ServiceResponseDto?> GetByIdAsync(Guid serviceId);
        Task<PagedResultDto<ServiceResponseDto>> GetActiveAsync(PaginationParams parameters, Guid? sportCenterId = null);
        Task<IEnumerable<ServiceResponseDto>> GetActiveForFieldAsync(Guid fieldId);
        Task<IEnumerable<ServiceResponseDto>> GetByCenterForOwnerAsync(Guid sportCenterId, Guid ownerId);
        Task<bool> IsUsedByBookingAsync(Guid serviceId);
        Task<ServiceResponseDto> CreateAsync(Guid ownerId, CreateServiceDto request);
        Task<ServiceResponseDto> UpdateAsync(Guid serviceId, Guid ownerId, UpdateServiceDto request);
        Task<ServiceResponseDto> SetStatusAsync(Guid serviceId, Guid ownerId, ServiceStatus status);
        Task ActivateAsync(Guid serviceId, Guid ownerId);
        Task DeactivateAsync(Guid serviceId, Guid ownerId);
        Task<ServiceRemovalResult> DeleteAsync(Guid serviceId, Guid ownerId);
        Task<IEnumerable<ServiceResponseDto>> SetFieldServicesAsync(Guid fieldId, Guid ownerId, IEnumerable<Guid> serviceIds);
        Task EnsureOfferedOnFieldAsync(Guid fieldId, IEnumerable<Guid> serviceIds);
    }
}
