using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SportManagement.DTOs.Favorites;
using SportManagement.DTOs.Favorites.Responses;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements
{
    public class FavoriteService : IFavoriteService
    {
        private readonly IFavoriteRepository _favoriteRepo;

        public FavoriteService(IFavoriteRepository favoriteRepo)
        {
            _favoriteRepo = favoriteRepo;
        }

        public async Task<IEnumerable<FavoriteResponseDto>> GetByUserAsync(Guid userId)
        {
            var items = await _favoriteRepo.GetByUserAsync(userId);
            return items.Select(MapToDto).ToList();
        }

        public async Task<FavoriteResponseDto> AddAsync(Guid userId, Guid sportCenterId)
        {
            var status = await _favoriteRepo.GetSportCenterStatusAsync(sportCenterId);

            if (status == null)
                throw new KeyNotFoundException("Sport center not found.");

            if (status != SportCenterStatus.Active)
                throw new InvalidOperationException("This Sport Center is not active.");

            if (await _favoriteRepo.ExistsAsync(userId, sportCenterId))
                throw new InvalidOperationException("This sport center is already in your favorites.");

            var favorite = new FavoriteSportCenters
            {
                UserId = userId,
                SportCenterId = sportCenterId
            };

            try
            {
                await _favoriteRepo.AddAsync(favorite);
            }
            catch (DbUpdateException ex) when (ex.GetBaseException() is SqlException sqlEx && (sqlEx.Number == 2601 || sqlEx.Number == 2627))
            {
                throw new InvalidOperationException(
                    "This sport center is already in your favorites.");
            }

            var item = await _favoriteRepo.GetItemByIdAsync(favorite.Id, userId) ?? throw new InvalidOperationException("Unable to load the newly created favorite.");

            return MapToDto(item);
        }

        public async Task RemoveAsync(Guid userId, Guid favoriteId)
        {
            var favorite = await _favoriteRepo.GetByIdAndUserAsync(favoriteId, userId);
            if (favorite == null)
                throw new KeyNotFoundException("Favorite not found.");

            await _favoriteRepo.DeleteAsync(favorite);
        }

        public Task<bool> IsFavoriteAsync(Guid userId, Guid sportCenterId)
            => _favoriteRepo.ExistsAsync(userId, sportCenterId);

        public async Task<bool> CanFavoriteAsync(Guid sportCenterId)
        {
            var status = await _favoriteRepo.GetSportCenterStatusAsync(sportCenterId);
            return status == SportCenterStatus.Active;
        }

        private static FavoriteResponseDto MapToDto(FavoriteListItem item)
        {
            return new FavoriteResponseDto
            {
                Id = item.Favorite.Id,
                CreatedAt = item.Favorite.CreatedAt,
                SportCenter = new FavoriteSportCenterDto
                {
                    Id = item.SportCenter.Id,
                    CenterName = item.SportCenter.CenterName,
                    Address = item.SportCenter.Address,
                    Description = item.SportCenter.Description,
                    Status = (int)item.SportCenter.Status,
                    ImageUrl = item.ImageUrl,
                    MinPricePerSlot = item.MinPricePerSlot,
                    AverageRating = item.AverageRating,
                    ReviewCount = item.ReviewCount
                }
            };
        }
    }
}