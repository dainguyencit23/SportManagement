using SportManagement.DTOs.Favorites;

namespace SportManagement.Services.Interfaces
{
    public interface IFavoriteService
    {
        Task<IEnumerable<FavoriteResponseDto>> GetByUserAsync(Guid userId);
        Task<FavoriteResponseDto> AddAsync(Guid userId, Guid sportCenterId);
        Task RemoveAsync(Guid userId, Guid favoriteId);
        Task<bool> IsFavoriteAsync(Guid userId, Guid sportCenterId);
        Task<bool> CanFavoriteAsync(Guid sportCenterId);
    }
}