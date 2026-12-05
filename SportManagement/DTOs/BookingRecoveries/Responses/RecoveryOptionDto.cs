namespace SportManagement.DTOs.BookingRecoveries.Responses
{
    public class RecoveryOptionDto
    {
        public Guid OptionId { get; set; }
        public Guid FieldId { get; set; }
        public string FieldName { get; set; } = string.Empty;
        public Guid SportCenterId { get; set; }
        public string SportCenterName { get; set; } = string.Empty;
        /// <summary>Street address, ward and province of the replacement field's sport center.</summary>
        public string SportCenterAddress { get; set; } = string.Empty;
        public DateOnly BookingDate { get; set; }
        public List<Guid> TimeSlotIds { get; set; } = new();
        public decimal Price { get; set; }
        // ADDED: Replacement price minus original price; never positive because only options at or below the original price are offered.
        public decimal PriceDifference { get; set; }
        public int Score { get; set; }
    }
}
