using SportManagement.DTOs.Notifications.Requests;
using SportManagement.DTOs.Notifications.Responses;

namespace SportManagement.Services.Interfaces
{
    public interface INotificationService
    {
        Task<NotificationDto> CreateAsync(CreateNotificationDto request);
        Task<NotificationDto?> GetByIdAsync(Guid notificationId, Guid userId);
        Task<NotificationListResponseDto> GetByUserIdAsync(Guid userId, int pageNumber, int pageSize);
        Task<int> GetUnreadCountAsync(Guid userId);
        Task<bool> MarkAsReadAsync(Guid userId, MarkNotificationAsReadDto request);
        Task<int> MarkAllAsReadAsync(Guid userId);
        Task NotifyRegistrationSucceededAsync(Guid userId);
        // Booking notifications
        Task NotifyBookingCreatedAsync(Guid bookingId);
        Task NotifyBookingConfirmedAsync(Guid bookingId);
        Task NotifyBookingCompletedAsync(Guid bookingId);
        Task NotifyBookingCancelledAsync(Guid bookingId);
        Task NotifyOwnerBookingCancelledAsync(Guid bookingId);
        Task NotifyBookingNoShowAsync(Guid bookingId);
        // Payment notifications
        Task NotifyPaymentCompletedAsync(Guid paymentId);
        Task NotifyPaymentFailedAsync(Guid paymentId);
        // Refund notifications
        Task NotifyRefundCompletedAsync(Guid refundId);
        Task NotifyRefundFailedAsync(Guid refundId);
        // Recovery notifications
        Task NotifyRecoveryCreatedAsync(Guid recoveryId);
        Task NotifyRecoveryOptionsAvailableAsync(Guid recoveryId);
        Task ResendRecoveryOptionsAvailableAsync(Guid recoveryId);
        Task NotifyRecoveryAcceptedAsync(Guid recoveryId);
        Task NotifyRecoveryRejectedAsync(Guid recoveryId);
        Task NotifyRecoveryExpiredAsync(Guid recoveryId);
        Task NotifySportCenterSuspendedAsync(Guid sportCenterId);
        Task NotifySportCenterReactivatedAsync(Guid sportCenterId);
        Task NotifyBookingsCancelledBySuspensionAsync(IEnumerable<Guid> bookingIds);
        Task NotifyOwnerApprovedAsync(Guid userId);
        Task NotifyOwnerRejectedAsync(Guid userId, string rejectionReason);
    }
}
