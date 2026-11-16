using SportManagement.Models;

namespace SportManagement.Repositories.Interfaces
{
    public interface IFavoriteRepository
    {
        Task<IEnumerable<FavoriteListItem>> GetByUserAsync(Guid userId);
        Task<bool> ExistsAsync(Guid userId, Guid sportCenterId);
        Task<FavoriteSportCenters?> GetByIdAndUserAsync(Guid favoriteId, Guid userId);
        Task<bool> CanFavoriteAsync(Guid sportCenterId);
        Task AddAsync(FavoriteSportCenters favorite);
        Task DeleteAsync(Guid favoriteId, Guid userId);
    }
    public record FavoriteListItem(
        FavoriteSportCenters Favorite,
        SportCenters Center,
        string? ThumbnailUrl,
        double? AverageRating,
        int ReviewCount);
}
