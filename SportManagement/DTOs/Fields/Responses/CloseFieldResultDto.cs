using SportManagement.Models;

namespace SportManagement.DTOs.Fields.Responses
{
    public class CloseFieldResultDto
    {
        public Guid FieldId { get; set; }
        public FieldStatus FieldStatus { get; set; }
        public int AffectedBookings { get; set; }
        public int RecoveriesCreated { get; set; }
        public int BookingsCancelled { get; set; }
        public int RefundsCompleted { get; set; }
        public int RefundsNotCompleted { get; set; }
        public int Failed { get; set; }
        public int NotificationsFailed { get; set; }
        public string Message { get; set; } = string.Empty;
    }
}
