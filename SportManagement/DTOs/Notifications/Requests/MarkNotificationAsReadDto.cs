using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Notifications.Requests
{
    public class MarkNotificationAsReadDto
    {
        [Required(ErrorMessage = "NotificationId is required")]
        public Guid NotificationId { get; set; }
    }
}
