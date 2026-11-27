using SportManagement.DTOs.Page;
using SportManagement.DTOs.SportCenters;
using SportManagement.Models;

namespace SportManagement.Services.Interfaces
{
    public interface ISportCenterService
    {
        // Player / public (Active centers only). Rating is part of the response DTO.
        Task<SportCenterResponseDto?> GetByIdAsync(Guid centerId);
        Task<SportCenterResponseDto?> GetActiveDetailAsync(Guid centerId);
        Task<PagedResultDto<SportCenterResponseDto>> SearchActiveAsync(string? keyword, PaginationParams parameters);

        // Owner (approved owner, own centers only) - Figure 3, 36a-36d
        Task<IEnumerable<SportCenterResponseDto>> GetByOwnerAsync(Guid ownerId);
        Task<SportCenterResponseDto?> GetOwnerDetailAsync(Guid centerId, Guid ownerId);   // also works while Suspended
        Task<SportCenterResponseDto> CreateAsync(Guid ownerId, CreateSportCenterDto request);
        Task<SportCenterResponseDto> UpdateAsync(Guid centerId, Guid ownerId, UpdateSportCenterDto request);
        Task DeleteAsync(Guid centerId, Guid ownerId);                                    // soft delete; throws with the reason
        Task AddImageAsync(Guid centerId, Guid ownerId, string imageUrl);                 // throws when not allowed
        Task RemoveImageAsync(Guid centerId, Guid ownerId, Guid imageId);                 // throws KeyNotFoundException if missing

        // Admin - Figure 36e, 36f (admin lists everything through search; filter by status for Inactive etc.)
        Task<PagedResultDto<SportCenterResponseDto>> SearchForAdminAsync(string? keyword, SportCenterStatus? status, PaginationParams parameters);
        Task<SportCenterResponseDto?> GetByIdForAdminAsync(Guid centerId);
        // Task<int> SuspendAsync(Guid centerId);   // TODO: add together with IRefundService.RefundNetPaidAsync
        Task ReactivateAsync(Guid centerId);
    }
}