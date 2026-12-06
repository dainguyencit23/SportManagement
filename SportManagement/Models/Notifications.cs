using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SportManagement.Models
{
    public enum NotificationStatus
    {
        Pending = 1,
        Sent = 2,
        Failed = 3
    }

    public enum NotificationTypes
    {
        General = 1,
        BookingCreated = 2,
        BookingConfirmed = 3,
        BookingCancelled = 4,
        BookingCompleted = 5,
        BookingNoShow = 6,
        PaymentSucceeded = 7,
        PaymentFailed = 8,
        RefundProcessed = 9,
        RefundFailed = 10,
        RecoveryCreated = 11,
        RecoveryOptionsAvailable = 12,
        RecoveryAccepted = 13,
        RecoveryRejected = 14,
        RecoveryExpired = 15,
        RegistrationSucceeded = 16,
        SportCenterSuspended = 17,
        SportCenterReactivated = 18,
        OwnerApproved = 19,
        OwnerRejected = 20,
        BookingsCancelledBySuspension = 21,
        RefundApprovalRequested = 22
    }

    public class Notifications
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();
        [Required(ErrorMessage = "Title is required")]
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int Type { get; set; }
        [Required]
        public Guid UserId { get; set; }
        [ForeignKey(nameof(UserId))]
        public virtual Users? User { get; set; }
        public Guid? BookingId { get; set; }
        [ForeignKey(nameof(BookingId))]
        public virtual Bookings? Booking { get; set; }
        public Guid? RecoveryId { get; set; }
        [ForeignKey(nameof(RecoveryId))]
        public virtual BookingRecoveries? Recovery { get; set; }
        public bool IsRead { get; set; } = false;
        public NotificationStatus Status { get; set; } = NotificationStatus.Pending;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
