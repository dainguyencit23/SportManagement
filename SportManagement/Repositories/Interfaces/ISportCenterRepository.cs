using SportManagement.Models;

namespace SportManagement.Repositories.Interfaces
{
    public interface ISportCenterRepository
    {
        // Player
        Task<SportCenters?> GetByIdAsync(Guid id);
        Task<SportCenters?> GetActiveDetailAsync(Guid id);
        Task<(IEnumerable<SportCenterListItem> Items, int TotalCount)> SearchActiveAsync(string? keyword, int pageNumber, int pageSize);

        // Owner
        Task<IEnumerable<SportCenterListItem>> GetByOwnerAsync(Guid ownerId);
        Task<SportCenters?> GetOwnerDetailAsync(Guid id, Guid ownerId);
        Task<SportCenters?> GetByIdAndOwnerAsync(Guid id, Guid ownerId);
        Task<bool> CloseAsync(Guid id, Guid ownerId);
        Task<bool> ReactivateAsync(Guid id, Guid ownerId);

        // Admin
        Task<IEnumerable<SportCenterListItem>> GetByAdminAsync();
        Task<IEnumerable<SportCenterListItem>> GetTrashByAdminAsync();
        Task<(IEnumerable<SportCenters> Items, int TotalCount)> SearchForAdminAsync(string? keyword, SportCenterStatus? status, int pageNumber, int pageSize);
        Task<SportCenters?> GetByIdForAdminAsync(Guid id);
        Task<bool> UnsuspendAsync(Guid id);

        // CRUD
        Task AddAsync(SportCenters center);
        Task UpdateAsync(SportCenters center);
        Task<bool> DeleteAsync(Guid id, Guid ownerId);
    }
    public record SportCenterListItem(
    SportCenters Center,
    string? ThumbnailUrl,
    double? AverageRating,
    int ReviewCount);
}
