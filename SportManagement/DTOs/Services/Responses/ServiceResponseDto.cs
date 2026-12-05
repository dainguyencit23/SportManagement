namespace SportManagement.DTOs.Services
{
    public class ServiceResponseDto
    {
        public Guid Id { get; set; }
        public string ServiceName { get; set; }
        public decimal Price { get; set; }
        public string? Type { get; set; }
        public string? Description { get; set; }
        public string Status { get; set; }
        public DateTime CreatedAt { get; set; }
        // ADDED: Owning sport center (null for legacy global services) and the fields that offer the service.
        public Guid? SportCenterId { get; set; }
        public string? SportCenterName { get; set; }
        public List<Guid> FieldIds { get; set; } = new();
    }
}
