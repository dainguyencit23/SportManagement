namespace SportManagement.DTOs.Availability.Responses
{
    public class FieldAvailabilityDto
    {
        public Guid FieldId { get; set; }
        public string FieldName { get; set; } = string.Empty;
        public DateTime? BookingDate { get; set; }
        public List<AvailableSlotDto> Slots { get; set; } = new();
    }
}

