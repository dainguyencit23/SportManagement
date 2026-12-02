using SportManagement.Models;

namespace SportManagement.Repositories.Interfaces
{
    public interface IReviewRepository
    {
        Task<Reviews?> GetByIdAsync(Guid id);
        Task<Reviews?> GetByIdAndUserAsync(Guid reviewId, Guid userId);
        Task<bool> ExistsForBookingAsync(Guid bookingId);
        Task<(IEnumerable<Reviews> Items, int TotalCount)> SearchAsync(Guid? sportCenterId, int? rating, string? keyword, int pageNumber, int pageSize);
        Task<RatingSummary> GetRatingSummaryAsync(Guid sportCenterId);

        Task AddAsync(Reviews review);
        Task UpdateAsync(Reviews review);
        Task DeleteAsync(Guid id);
    }

    public record RatingSummary(double? Average, int Count);
}