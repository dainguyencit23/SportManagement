using SportManagement.Models;

namespace SportManagement.DTOs.Notifications.Responses

{
    public class NotificationDto
    {
        public Guid Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public NotificationTypes Type { get; set; }
        public Guid? BookingId { get; set; }
        public Guid? RecoveryId { get; set; }
        public bool? IsRead { get; set; }
        public DateTime? CreatedAt { get; set; } = DateTime.Now;
    }
}
