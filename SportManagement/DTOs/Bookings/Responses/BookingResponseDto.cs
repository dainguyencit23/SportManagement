using SportManagement.Models;

namespace SportManagement.DTOs.Bookings.Responses
{
    public class BookingResponseDto
    {
        public Guid Id { get; set; }
        public Guid UserId { get; set; }
        public Guid FieldId { get; set; }
        public DateOnly? BookingDate { get; set; }
        public decimal TotalPrice { get; set; }
        public BookingStatus Status { get; set; }
        public string? CheckInCode { get; set; }
        public bool PaidAtVenue { get; set; }
        public DateTime? CheckedInAt { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? CancelledAt { get; set; }
        public string? CancellationReason { get; set; }
        public string? FieldName { get; set; }
        public string? FieldType { get; set; }
        public Guid? SportCenterId { get; set; }
        public string? SportCenterName { get; set; }
        public string? SportCenterAddress { get; set; }
        public TimeOnly? StartTime { get; set; }
        public TimeOnly? EndTime { get; set; }
        public Guid? ActiveRecoveryId { get; set; }
        public DateTime? RecoveryExpiresAt { get; set; }
    }
}
