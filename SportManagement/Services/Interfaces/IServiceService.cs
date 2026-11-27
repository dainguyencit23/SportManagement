using SportManagement.DTOs.Page;
using SportManagement.DTOs.Services;
using SportManagement.Models;

namespace SportManagement.Services.Interfaces
{
    /// <summary>What Remove Service did (Figure 34): used services are only set to Inactive.</summary>
    public enum ServiceRemovalResult
    {
        Deleted,
        Deactivated
    }

    public interface IServiceService
    {
        // View Services (Figure 4, 11). Services are shared by all sport centers.
        Task<ServiceResponseDto?> GetByIdAsync(Guid serviceId);                                  // any status (Admin detail)
        Task<PagedResultDto<ServiceResponseDto>> GetActiveAsync(PaginationParams parameters);     // Player: Active only
        Task<IEnumerable<ServiceResponseDto>> GetListAsync(ServiceStatus? status, string? keyword); // Admin list
        Task<bool> IsUsedByBookingAsync(Guid serviceId);

        // Admin only (Figure 11, 34)
        Task<ServiceResponseDto> CreateAsync(Guid adminId, CreateServiceDto request);
        Task<ServiceResponseDto> UpdateAsync(Guid serviceId, Guid adminId, UpdateServiceDto request);
        Task<ServiceResponseDto> SetStatusAsync(Guid serviceId, Guid adminId, ServiceStatus status);  // NEW: Active / Inactive / OutOfStock
        Task ActivateAsync(Guid serviceId, Guid adminId);
        Task DeactivateAsync(Guid serviceId, Guid adminId);
        Task<ServiceRemovalResult> DeleteAsync(Guid serviceId, Guid adminId);                     // used -> Inactive, otherwise deleted
    }
}