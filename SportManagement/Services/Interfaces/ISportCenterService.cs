using SportManagement.DTOs.Page;
using SportManagement.DTOs.SportCenters;
using SportManagement.Models;

namespace SportManagement.Services.Interfaces
{
    public interface ISportCenterService
    {
        Task<SportCenterResponseDto?> GetActiveDetailAsync(Guid centerId);
        Task<PagedResultDto<SportCenterResponseDto>> SearchActiveAsync(string? keyword, PaginationParams parameters, string? fieldType = null);

        Task<IEnumerable<SportCenterResponseDto>> GetByOwnerAsync(Guid ownerId);
        Task<SportCenterResponseDto?> GetOwnerDetailAsync(Guid centerId, Guid ownerId);
        Task<SportCenterResponseDto> CreateAsync(Guid ownerId, CreateSportCenterDto request);
        Task<SportCenterResponseDto> UpdateAsync(Guid centerId, Guid ownerId, UpdateSportCenterDto request);
        Task DeleteAsync(Guid centerId, Guid ownerId);
        Task AddImageAsync(Guid centerId, Guid ownerId, string imageUrl);
        Task<IReadOnlyList<SportCenterImageDto>> UploadImagesAsync(Guid centerId, Guid ownerId, IReadOnlyCollection<IFormFile> files);
        Task<SportCenterImageDto> ReplaceImageAsync(Guid centerId, Guid ownerId, Guid imageId, IFormFile file);
        Task RemoveImageAsync(Guid centerId, Guid ownerId, Guid imageId);
        Task<PagedResultDto<SportCenterResponseDto>> SearchForAdminAsync(string? keyword, SportCenterStatus? status, PaginationParams parameters);
        Task<SportCenterResponseDto?> GetByIdForAdminAsync(Guid centerId);
        Task<IReadOnlyList<Guid>?> SuspendAsync(Guid centerId, Guid adminId, string reason);
        Task ReactivateAsync(Guid centerId, Guid adminId);
    }
}