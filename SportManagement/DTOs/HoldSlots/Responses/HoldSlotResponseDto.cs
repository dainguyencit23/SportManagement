namespace SportManagement.DTOs.HoldSlots.Responses
{
    public class HoldSlotResponseDto
    {
        public bool IsSuccess { get; set; }
        /// <summary>Gets or sets the hold identifier.</summary>
        public Guid HoldSlotId { get; set; }
        /// <summary>Gets or sets the held field identifier.</summary>
        public Guid FieldId { get; set; }
        /// <summary>Gets or sets the booking date.</summary>
        public DateOnly BookingDate { get; set; }
        public List<Guid> TimeSlotIds { get; set; } = new();
        public DateTime? ExpiresAt { get; set; }
        public string Message { get; set; } = string.Empty;
    }
}

