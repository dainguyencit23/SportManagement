using SportManagement.DTOs.SportCenters;

namespace SportManagement.DTOs.Favorites
{
    public class FavoriteResponseDto
    {
        public int Id { get; set; }
        public DateTime CreatedAt { get; set; }
        public SportCenterResponseDto SportCenter { get; set; } = new SportCenterResponseDto();
    }
}
