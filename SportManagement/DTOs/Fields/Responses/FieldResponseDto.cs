namespace SportManagement.DTOs.Fields
{
    public class FieldResponseDto
    {
        public Guid Id { get; set; }
        public Guid SportCenterId { get; set; }
        public string FieldName { get; set; } = string.Empty;
        public string FieldType { get; set; } = string.Empty;
        public decimal? PricePerSlot { get; set; }
        public string Status { get; set; } = string.Empty;
        public DateTime? CreatedAt { get; set; }
    }
}
