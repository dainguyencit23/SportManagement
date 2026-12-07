using SportManagement.Models;

namespace SportManagement.DTOs.Fields.Responses
{
    public class CloseFieldResultDto
    {
        public Guid FieldId { get; set; }
        public FieldStatus FieldStatus { get; set; }
        // Number of upcoming Confirmed bookings affected by closing the field
        public int AffectedBookings { get; set; }
        // Bookings for which replacement options were sent to the player
        public int RecoveriesCreated { get; set; }
        // Bookings with no replacement field, so they were cancelled.
        public int BookingsCancelled { get; set; }
        public int RefundsCompleted { get; set; }
        public int RefundsNotCompleted { get; set; }
        public int Failed { get; set; }
        public int NotificationsFailed { get; set; }
        public string Message { get; set; } = string.Empty;
    }
}
