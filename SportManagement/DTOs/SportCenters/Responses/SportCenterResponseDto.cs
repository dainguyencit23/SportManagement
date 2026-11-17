namespace SportManagement.DTOs.SportCenters
{
    public class SportCenterResponseDto
    {
        public Guid Id { get; set; }
        public string CenterName { get; set; }
        public string Address { get; set; }
        public string? Description { get; set; }
        public string Status { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? ThumbnailUrl { get; set; }
        public double? AverageRating { get; set; }
        public int ReviewCount { get; set; }
    }
}
