using SportManagement.DTOs.Fields;

namespace SportManagement.DTOs.SportCenters
{
    public class SportCenterResponseDto
    {
        public Guid Id { get; set; }
        /// <summary>Owner of the center; lets admin screens look up the owner's profile.</summary>
        public Guid OwnerId { get; set; }
        public string CenterName { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string Status { get; set; } = string.Empty;
        public DateTime? CreatedAt { get; set; }
        public string? ThumbnailUrl { get; set; }
        public double? AverageRating { get; set; }
        public int ReviewCount { get; set; }

        public List<SportCenterImageDto> Images { get; set; } = new();
        public List<FieldResponseDto> Fields { get; set; } = new();
    }

    public class SportCenterImageDto
    {
        public Guid Id { get; set; }
        public string? ImageUrl { get; set; }
    }
}