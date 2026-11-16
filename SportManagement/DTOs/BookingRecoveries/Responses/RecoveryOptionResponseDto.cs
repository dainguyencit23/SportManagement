namespace SportManagement.DTOs.BookingRecoveries.Responses
{
    public class RecoveryOptionResponseDto
    {
        public Guid RecoveryId { get; set; }
        public DateTime ExpiresAt { get; set; }
        public List<RecoveryOptionDto> Options { get; set; } = new();
    }
}
