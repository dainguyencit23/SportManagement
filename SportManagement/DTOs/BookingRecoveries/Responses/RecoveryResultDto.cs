namespace SportManagement.DTOs.BookingRecoveries.Responses
{
    public class RecoveryResultDto
    {
        public bool IsSuccess { get; set; }
        public Guid RecoveryId { get; set; }
        public Guid? BookingId { get; set; }
        public Guid? SelectedOptionId { get; set; }
        public Guid? PaymentId { get; set; }
        public string? PaymentUrl { get; set; }
        public bool? RefundCompleted { get; set; }
        public bool NotificationFailed { get; set; }
        public RecoveryPriceDifferenceDto? PriceDifference { get; set; }
        public string Message { get; set; } = string.Empty;
    }
}
