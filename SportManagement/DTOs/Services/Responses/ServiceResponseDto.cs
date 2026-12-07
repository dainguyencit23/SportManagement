namespace SportManagement.DTOs.Services
{
    public class ServiceResponseDto
    {
        public Guid Id { get; set; }
        public string ServiceName { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public string? Type { get; set; }
        public string? Description { get; set; }
        public string Status { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public Guid? SportCenterId { get; set; }
        public string? SportCenterName { get; set; }
        public List<Guid> FieldIds { get; set; } = new();
    }
}
