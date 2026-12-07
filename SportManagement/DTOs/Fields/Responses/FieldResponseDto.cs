namespace SportManagement.DTOs.Fields
{
    public class FieldResponseDto
    {
        public Guid Id { get; set; }
        public Guid SportCenterId { get; set; }
        public string FieldName { get; set; }
        public string FieldType { get; set; }
        public decimal? PricePerSlot { get; set; }
        public string Status { get; set; }
        public DateTime? CreatedAt { get; set; }
    }
}
