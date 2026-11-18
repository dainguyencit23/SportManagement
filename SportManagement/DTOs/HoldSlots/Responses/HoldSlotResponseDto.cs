namespace SportManagement.DTOs.HoldSlots.Responses
{
    public class HoldSlotResponseDto
    {
        public Guid? HoldSlotId { get; set; }
        public bool IsSuccess { get; set; }
        public List<Guid> TimeSlotIds { get; set; } = new();
        public DateTime? ExpiresAt { get; set; }
        public string Message { get; set; } = string.Empty;
    }
}

