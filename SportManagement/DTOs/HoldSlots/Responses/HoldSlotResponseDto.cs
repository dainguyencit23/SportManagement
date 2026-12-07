namespace SportManagement.DTOs.HoldSlots.Responses
{
    public class HoldSlotResponseDto
    {
        public bool IsSuccess { get; set; }
        public Guid HoldSlotId { get; set; }
        public Guid FieldId { get; set; }
        public DateOnly BookingDate { get; set; }
        public List<Guid> TimeSlotIds { get; set; } = new();
        public DateTime? ExpiresAt { get; set; }
        public string Message { get; set; } = string.Empty;
    }
}

