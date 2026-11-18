namespace SportManagement.Services.Interfaces;

public interface INotificationService
{
    Task NotifyAsync(Guid userId, Guid? bookingId, string title, string description);
}
