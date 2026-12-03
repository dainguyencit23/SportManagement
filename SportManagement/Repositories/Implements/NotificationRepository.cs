using Microsoft.EntityFrameworkCore;
using SportManagement.Data;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;

namespace SportManagement.Repositories.Implements
{
    public class NotificationRepository : INotificationRepository
    {
        private readonly AppDbContext _context;

        public NotificationRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<Notifications?> GetByIdAsync(Guid id)
        {
            return await _context.Notifications
                .Include(notification => notification.Booking)
                .FirstOrDefaultAsync(notification => notification.Id == id);
        }

        public Task<Notifications?> GetLatestByRecoveryAndTypeAsync(Guid recoveryId, int type)
        {
            return _context.Notifications
                .AsNoTracking()
                .Where(notification => notification.RecoveryId == recoveryId && notification.Type == type)
                .OrderByDescending(notification => notification.CreatedAt)
                .FirstOrDefaultAsync();
        }

        public async Task<(IEnumerable<Notifications> Items, int TotalCount, int UnreadCount)> GetByUserIdAsync(
            Guid userId,
            int pageNumber,
            int pageSize)
        {
            var query = _context.Notifications
                .Where(notification => notification.UserId == userId)
                .AsNoTracking();

            var totalCount = await query.CountAsync();
            var unreadCount = await query.CountAsync(notification => notification.IsRead != true);
            var items = await query
                .Include(notification => notification.Booking)
                .OrderByDescending(notification => notification.CreatedAt)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount, unreadCount);
        }

        public async Task<int> GetUnreadCountAsync(Guid userId)
        {
            return await _context.Notifications
                .CountAsync(notification =>
                    notification.UserId == userId &&
                    notification.IsRead != true);
        }

        public async Task AddAsync(Notifications notification)
        {
            await _context.Notifications.AddAsync(notification);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(Notifications notification)
        {
            _context.Notifications.Update(notification);
            await _context.SaveChangesAsync();
        }

        public async Task<bool> MarkAsReadAsync(Guid notificationId, Guid userId)
        {
            var notification = await _context.Notifications
                .FirstOrDefaultAsync(item =>
                    item.Id == notificationId &&
                    item.UserId == userId);

            if (notification == null)
                return false;
            if (notification.IsRead != true)
            {
                notification.IsRead = true;
                await _context.SaveChangesAsync();
            }

            return true;
        }

        public async Task<int> MarkAllAsReadAsync(Guid userId)
        {
            var notifications = await _context.Notifications
                .Where(notification =>
                    notification.UserId == userId &&
                    notification.IsRead != true)
                .ToListAsync();

            foreach (var notification in notifications)
                notification.IsRead = true;
            if (notifications.Count > 0)
                await _context.SaveChangesAsync();

            return notifications.Count;
        }
    }
}
