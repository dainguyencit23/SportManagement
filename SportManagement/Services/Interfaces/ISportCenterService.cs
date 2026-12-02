using SportManagement.DTOs.Page;
using SportManagement.DTOs.SportCenters;
using SportManagement.Models;

namespace SportManagement.Services.Interfaces
{
    public interface ISportCenterService
    {
        Task<SportCenterResponseDto?> GetActiveDetailAsync(Guid centerId);
        Task<PagedResultDto<SportCenterResponseDto>> SearchActiveAsync(string? keyword, PaginationParams parameters);

        Task<IEnumerable<SportCenterResponseDto>> GetByOwnerAsync(Guid ownerId);
        Task<SportCenterResponseDto?> GetOwnerDetailAsync(Guid centerId, Guid ownerId);
        Task<SportCenterResponseDto> CreateAsync(Guid ownerId, CreateSportCenterDto request);
        Task<SportCenterResponseDto> UpdateAsync(Guid centerId, Guid ownerId, UpdateSportCenterDto request);
        Task DeleteAsync(Guid centerId, Guid ownerId);
        Task AddImageAsync(Guid centerId, Guid ownerId, string imageUrl);
        Task RemoveImageAsync(Guid centerId, Guid ownerId, Guid imageId);
        Task<PagedResultDto<SportCenterResponseDto>> SearchForAdminAsync(string? keyword, SportCenterStatus? status, PaginationParams parameters);
        Task<SportCenterResponseDto?> GetByIdForAdminAsync(Guid centerId);
        // ADDED: Figure 36e.
        /// <summary>Suspends an Active sport center, cancels its upcoming Confirmed bookings, refunds them, and notifies.</summary>
        /// <param name="centerId">The sport center to suspend.</param>
        /// <param name="adminId">An active administrator.</param>
        /// <returns>The number of cancelled bookings.</returns>
        /// <exception cref="UnauthorizedAccessException">The caller is not an active administrator.</exception>
        /// <exception cref="KeyNotFoundException">The sport center does not exist.</exception>
        /// <exception cref="InvalidOperationException">The sport center is not Active.</exception>
        Task<int> SuspendAsync(Guid centerId, Guid adminId);
        Task ReactivateAsync(Guid centerId, Guid adminId);
    }
}