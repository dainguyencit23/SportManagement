using SportManagement.Models;

namespace SportManagement.Repositories.Interfaces
{
    public interface ISportCenterRepository
    {
        // Rating / bookings
        Task<(double? Average, int Count)> GetRatingAsync(Guid sportCenterId);
        Task<bool> HasUpcomingConfirmedBookingsAsync(Guid sportCenterId);

        // Player
        Task<SportCenters?> GetByIdAsync(Guid id);
        Task<SportCenters?> GetActiveDetailAsync(Guid id);

        Task<(IEnumerable<SportCenterListItem> Items, int TotalCount)> SearchActiveAsync(string? keyword, int pageNumber, int pageSize, string? fieldType = null);

        // Owner
        Task<IEnumerable<SportCenterListItem>> GetByOwnerAsync(Guid ownerId);
        Task<SportCenters?> GetOwnerDetailAsync(Guid id, Guid ownerId);
        Task<SportCenters?> GetByIdAndOwnerAsync(Guid id, Guid ownerId);

        // Admin
        Task<(IEnumerable<SportCenters> Items, int TotalCount)> SearchForAdminAsync(string? keyword, SportCenterStatus? status, int pageNumber, int pageSize);
        Task<SportCenters?> GetByIdForAdminAsync(Guid id);
        Task<bool> UnsuspendAsync(Guid id);

        // CRUD
        Task AddAsync(SportCenters center);
        Task UpdateAsync(SportCenters center);
        Task<bool> DeleteAsync(Guid id, Guid ownerId);

        // Images
        Task<SportCenterImages?> GetImageAsync(Guid imageId, Guid sportCenterId);
        Task AddImageAsync(SportCenterImages image);
        Task AddImagesAsync(IEnumerable<SportCenterImages> images);
        Task UpdateImageAsync(SportCenterImages image);
        Task<bool> DeleteImageAsync(Guid imageId, Guid sportCenterId);
        Task<Dictionary<Guid, (double? Average, int Count)>> GetRatingsAsync(IEnumerable<Guid> sportCenterIds);
        Task<IReadOnlyList<Guid>?> SuspendAsync(Guid id, string reason);
    }

    public record SportCenterListItem(
        SportCenters Center,
        string? ThumbnailUrl,
        double? AverageRating,
        int ReviewCount,
        decimal? MinPricePerSlot = null,
        List<string>? FieldTypes = null);
}