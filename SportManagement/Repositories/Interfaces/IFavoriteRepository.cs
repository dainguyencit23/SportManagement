using SportManagement.Models;

namespace SportManagement.Repositories.Interfaces
{
    public interface IFavoriteRepository
    {
        Task<IEnumerable<FavoriteListItem>> GetByUserAsync(Guid userId);
        Task<FavoriteListItem?> GetItemByIdAsync(Guid favoriteId, Guid userId);
        Task<FavoriteSportCenters?> GetByIdAndUserAsync(Guid favoriteId, Guid userId);
        Task<bool> ExistsAsync(Guid userId, Guid sportCenterId);
        Task<SportCenterStatus?> GetSportCenterStatusAsync(Guid sportCenterId);
        Task AddAsync(FavoriteSportCenters favorite);
        Task DeleteAsync(FavoriteSportCenters favorite);
    }

    // Projection type returned by the repository (NOT a database entity, no DbSet needed)
    public record FavoriteListItem(
        FavoriteSportCenters Favorite,
        SportCenters SportCenter,
        string? ImageUrl,
        double? AverageRating,
        int ReviewCount,
        decimal? MinPricePerSlot);
}

