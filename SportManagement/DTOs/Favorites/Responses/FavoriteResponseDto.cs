using SportManagement.DTOs.Favorites.Responses;
using SportManagement.DTOs.SportCenters;

namespace SportManagement.DTOs.Favorites
{
    public class FavoriteResponseDto
    {
        public Guid Id { get; set; }
        public DateTime? CreatedAt { get; set; }
        public FavoriteSportCenterDto SportCenter { get; set; } = new FavoriteSportCenterDto();
    }
}
