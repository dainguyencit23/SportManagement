namespace SportManagement.DTOs.Favorites.Responses
{
    public class FavoriteSportCenterDto
    {
        public Guid Id { get; set; }
        public string CenterName { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        /// <summary>Address, ward and province joined for display.</summary>
        public string FullAddress { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int Status { get; set; }
        public string? ImageUrl { get; set; }
        public decimal? MinPricePerSlot { get; set; }
        public double? AverageRating { get; set; }
        public int ReviewCount { get; set; }
    }
}
