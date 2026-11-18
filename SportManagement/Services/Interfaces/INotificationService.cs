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
        Task NotifyLoginSucceededAsync(Guid userId);
        Task NotifyBookingCreatedAsync(Guid bookingId);
        Task NotifyBookingConfirmedAsync(Guid bookingId);
        Task NotifyBookingCompletedAsync(Guid bookingId);
        Task NotifyBookingCancelledAsync(Guid bookingId);
        Task NotifyPaymentCompletedAsync(Guid paymentId);
        Task NotifyPaymentFailedAsync(Guid paymentId);
        Task NotifyRefundCompletedAsync(Guid refundId);
        Task NotifyRecoveryCreatedAsync(Guid recoveryId);
        Task NotifyRecoveryOptionsAvailableAsync(Guid recoveryId);
        Task NotifyRecoveryAcceptedAsync(Guid recoveryId);
        Task NotifyRecoveryRejectedAsync(Guid recoveryId);
        Task NotifyRecoveryExpiredAsync(Guid recoveryId);
    }
}
