using SportManagement.Models;

namespace SportManagement.Repositories.Interfaces
{
    public interface INotificationRepository
    {
        Task<Notifications?> GetByIdAsync(Guid id);
        Task<Notifications?> GetLatestByRecoveryAndTypeAsync(Guid recoveryId, int type);
        Task<(IEnumerable<Notifications> Items, int TotalCount, int UnreadCount)> GetByUserIdAsync(
            Guid userId,
            int pageNumber,
            int pageSize);
        Task<int> GetUnreadCountAsync(Guid userId);
        Task AddAsync(Notifications notification);
        Task UpdateAsync(Notifications notification);
        Task<bool> MarkAsReadAsync(Guid notificationId, Guid userId);
        Task<int> MarkAllAsReadAsync(Guid userId);
    }
}
