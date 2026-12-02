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
        Task<PagedResultDto<ServiceResponseDto>> GetActiveAsync(PaginationParams parameters);    
        Task<IEnumerable<ServiceResponseDto>> GetListAsync(ServiceStatus? status, string? keyword);
        Task<bool> IsUsedByBookingAsync(Guid serviceId);

        Task<ServiceResponseDto> CreateAsync(Guid adminId, CreateServiceDto request);
        Task<ServiceResponseDto> UpdateAsync(Guid serviceId, Guid adminId, UpdateServiceDto request);
        Task<ServiceResponseDto> SetStatusAsync(Guid serviceId, Guid adminId, ServiceStatus status);  
        Task ActivateAsync(Guid serviceId, Guid adminId);
        Task DeactivateAsync(Guid serviceId, Guid adminId);
        Task<ServiceRemovalResult> DeleteAsync(Guid serviceId, Guid adminId);                     
    }
}