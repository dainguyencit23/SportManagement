namespace SportManagement.DTOs.BookingRecoveries.Responses
{
    public class RecoveryOptionDto
    {
        public Guid OptionId { get; set; }
        public Guid FieldId { get; set; }
        public string FieldName { get; set; } = string.Empty;
        public Guid SportCenterId { get; set; }
        public string SportCenterName { get; set; } = string.Empty;
        public DateOnly BookingDate { get; set; }
        public List<Guid> TimeSlotIds { get; set; } = new();
        public decimal Price { get; set; }
        public decimal Score { get; set; }
    }
}
