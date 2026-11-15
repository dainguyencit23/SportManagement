using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.HoldSlots.Requests
{
    public class HoldSlotRequestDto
    {
        [Required]
        public Guid FieldId { get; set; }
        [Required]
        public DateTime BookingDate { get; set; }
        public List<Guid> TimeSlotIds { get; set; } = new();
    }
}

