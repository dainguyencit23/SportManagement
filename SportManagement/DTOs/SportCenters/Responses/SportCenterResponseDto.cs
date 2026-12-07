using SportManagement.DTOs.Fields;

namespace SportManagement.DTOs.SportCenters
{
    public class SportCenterResponseDto
    {
        public Guid Id { get; set; }
        public Guid OwnerId { get; set; }
        public string CenterName { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? WardCode { get; set; }
        public string? WardName { get; set; }
        public string? ProvinceCode { get; set; }
        public string? ProvinceName { get; set; }
        public string FullAddress { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateTime? CreatedAt { get; set; }
        public string? ThumbnailUrl { get; set; }
        public double? AverageRating { get; set; }
        public int ReviewCount { get; set; }
        public decimal? MinPricePerSlot { get; set; }
        public List<string> FieldTypes { get; set; } = new();
        public List<SportCenterImageDto> Images { get; set; } = new();
        public List<FieldResponseDto> Fields { get; set; } = new();
    }

    public class SportCenterImageDto
    {
        public Guid Id { get; set; }
        public string? ImageUrl { get; set; }
    }
}