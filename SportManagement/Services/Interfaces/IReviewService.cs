using SportManagement.DTOs.Page;
using SportManagement.DTOs.Reviews;
using SportManagement.Repositories.Interfaces;

namespace SportManagement.Services.Interfaces
{
    public interface IReviewService
    {
        Task<ReviewResponseDto?> GetByIdAsync(Guid reviewId);
        Task<PagedResultDto<ReviewResponseDto>> SearchAsync(
            Guid? sportCenterId, int? rating, string? keyword, PaginationParams parameters);
        Task<RatingSummary> GetRatingSummaryAsync(Guid sportCenterId);
        Task<PagedResultDto<ReviewResponseDto>> GetMineAsync(Guid userId, PaginationParams parameters);

        Task<ReviewResponseDto> CreateAsync(Guid userId, CreateReviewDto request);
        Task<ReviewResponseDto> UpdateAsync(Guid reviewId, Guid userId, UpdateReviewDto request);
        Task DeleteAsync(Guid reviewId, Guid userId);

        Task<PagedResultDto<ReviewResponseDto>> GetBySportCenterForOwnerAsync(Guid sportCenterId, Guid ownerId, int? rating, string? keyword, PaginationParams parameters);

        Task ModerateDeleteAsync(Guid reviewId, Guid adminId);
    }
}