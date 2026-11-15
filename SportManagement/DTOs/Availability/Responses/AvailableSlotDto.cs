namespace SportManagement.DTOs.Availability.Responses
{
    public class AvailableSlotDto
    {
        public Guid SlotId { get; set; }
        public TimeOnly? StartTime { get; set; }
        public TimeOnly? EndTime { get; set; }
        public bool IsAvailable { get; set; }
    }
}

