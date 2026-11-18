using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements;

public sealed class NotificationService : INotificationService
{
    private readonly INotificationRepository _notifications;

    public NotificationService(INotificationRepository notifications) => _notifications = notifications;

    public async Task NotifyAsync(Guid userId, Guid? bookingId, string title, string description)
    {
        await _notifications.AddAsync(new Notifications
        {
            UserId = userId,
            BookingId = bookingId,
            Title = title,
            Description = description,
            IsRead = false,
            Status = NotificationStatus.Sent
        });
        // TODO: add an email sender after the email provider is selected; email failure must not affect this record.
    }
}
