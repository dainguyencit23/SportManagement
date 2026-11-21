using System.ComponentModel.DataAnnotations;
using SportManagement.Models;

namespace SportManagement.DTOs.Notifications.Requests
{
    public class CreateNotificationDto
    {
        [Required(ErrorMessage = "UserId is required")]
        public Guid UserId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public NotificationTypes Type { get; set; }
        public Guid? BookingId { get; set; }
        public Guid? RecoveryId { get; set; }
    }
}
