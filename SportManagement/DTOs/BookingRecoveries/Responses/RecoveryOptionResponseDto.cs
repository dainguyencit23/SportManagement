using SportManagement.Models;

namespace SportManagement.DTOs.BookingRecoveries.Responses
{
    public class RecoveryOptionResponseDto
    {
        public Guid RecoveryId { get; set; }
        public Guid BookingId { get; set; }
        public string? Reason { get; set; }
        public BookingRecoveryStatus Status { get; set; }
        public DateTime? ExpiresAt { get; set; }
        public List<RecoveryOptionDto> Options { get; set; } = new();
    }
}
