using SportManagement.Models;

namespace SportManagement.DTOs.Fields.Responses
{
    public class CloseFieldResultDto
    {
        public Guid FieldId { get; set; }
        public FieldStatus FieldStatus { get; set; }
        // Số booking Confirmed sắp tới bị ảnh hưởng bởi việc đóng sân
        public int AffectedBookings { get; set; }
        // Booking đã có phương án thay thế gửi cho Player
        public int RecoveriesCreated { get; set; }
        // Booking không có sân thay thế nên bị hủy.
        public int BookingsCancelled { get; set; }
        public int RefundsCompleted { get; set; }
        public int RefundsNotCompleted { get; set; }
        public int Failed { get; set; }
        public int NotificationsFailed { get; set; }
        public string Message { get; set; } = string.Empty;
    }
}
