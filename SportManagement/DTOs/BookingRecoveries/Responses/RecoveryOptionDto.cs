using SportManagement.Models;

namespace SportManagement.DTOs.BookingRecoveries.Responses
{
    public class RecoveryOptionDto
    {
        public Guid OptionId { get; set; }
        public string SportCenterAddress { get; set; } = string.Empty;
        public Guid? PaymentId { get; set; }
        public PaymentStatus? PaymentStatus { get; set; }
        public Guid FieldId { get; set; }
        public string FieldName { get; set; } = string.Empty;
        public Guid SportCenterId { get; set; }
        public string SportCenterName { get; set; } = string.Empty;
        public DateOnly BookingDate { get; set; }
        public List<Guid> TimeSlotIds { get; set; } = new();
        public decimal Price { get; set; }
        public decimal PriceDifference { get; set; }
        public RecoveryAdjustmentType AdjustmentType { get; set; }
        public int Score { get; set; }
    }
}