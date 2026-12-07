using Microsoft.EntityFrameworkCore;
using SportManagement.Data;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;

namespace SportManagement.Repositories.Implements
{
    public class BookingRecoveryRepository : IBookingRecoveryRepository
    {
        private readonly AppDbContext _context;

        public BookingRecoveryRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<BookingRecoveries?> GetByIdAsync(Guid id)
        {
            return await RecoveryQuery()
                .FirstOrDefaultAsync(recovery => recovery.Id == id);
        }

        public async Task<BookingRecoveries?> GetByBookingIdAsync(Guid bookingId)
        {
            return await RecoveryQuery()
                .Where(recovery => recovery.BookingId == bookingId)
                .OrderByDescending(recovery => recovery.CreatedAt)
                .FirstOrDefaultAsync();
        }

        public async Task<RecoveryOptions?> GetOptionByIdNoTrackingAsync(Guid optionId)
        {
            return await _context.RecoveryOptions
                .Include(option => option.Recovery)
                .AsNoTracking()
                .FirstOrDefaultAsync(option => option.Id == optionId);
        }

        public async Task<bool> HasActiveRecoveryAsync(Guid bookingId)
        {
            return await _context.BookingRecoveries
                .AnyAsync(recovery =>
                    recovery.BookingId == bookingId &&
                    (recovery.Status == BookingRecoveryStatus.Pending ||
                     recovery.Status == BookingRecoveryStatus.OptionsAvailable ||
                     recovery.Status == BookingRecoveryStatus.AwaitingUserConfirmation ||
                     recovery.Status == BookingRecoveryStatus.Failed));
        }

        public async Task<IReadOnlyList<BookingRecoveries>> GetByStatusAsync(BookingRecoveryStatus status, int take)
        {
            return await RecoveryQuery()
                .Where(recovery => recovery.Status == status)
                .OrderBy(recovery => recovery.CreatedAt)
                .Take(Math.Max(1, take))
                .ToListAsync();
        }

        public async Task<IEnumerable<BookingRecoveries>> GetExpiredAsync(DateTime currentTime)
        {
            return await RecoveryQuery()
                .Where(recovery =>
                    recovery.ExpiresAt.HasValue &&
                    recovery.ExpiresAt.Value <= currentTime &&
                    (recovery.Status == BookingRecoveryStatus.Pending ||
                     recovery.Status == BookingRecoveryStatus.OptionsAvailable ||
                     recovery.Status == BookingRecoveryStatus.AwaitingUserConfirmation))
                .ToListAsync();
        }

        public async Task AddAsync(BookingRecoveries recovery)
        {
            await _context.BookingRecoveries.AddAsync(recovery);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(BookingRecoveries recovery)
        {
            _context.BookingRecoveries.Update(recovery);
            await _context.SaveChangesAsync();
        }

        public async Task<bool> TryTransitionAsync(Guid recoveryId, IReadOnlyCollection<BookingRecoveryStatus> from,
            BookingRecoveryStatus to, DateTime? resolvedAt,
            DateTime? expiresAtOnOrBefore = null, DateTime? notExpiredAt = null)
        {
            var allowed = from.ToArray();

            var query = _context.BookingRecoveries
                .Where(r => r.Id == recoveryId && allowed.Contains(r.Status));

            if (expiresAtOnOrBefore.HasValue)
            {
                var limit = expiresAtOnOrBefore.Value;
                query = query.Where(r => r.ExpiresAt != null && r.ExpiresAt <= limit);
            }

            if (notExpiredAt.HasValue)
            {
                var limit = notExpiredAt.Value;
                query = query.Where(r => r.ExpiresAt == null || r.ExpiresAt > limit);
            }

            var rows = await query.ExecuteUpdateAsync(s => s
                .SetProperty(r => r.Status, to)
                .SetProperty(r => r.ResolvedAt, resolvedAt));

            if (rows > 0)
            {
                // ExecuteUpdate bypasses the change tracker: reload the tracked entity so stale state is not read
                var entry = _context.ChangeTracker.Entries<BookingRecoveries>()
                    .FirstOrDefault(e => e.Entity.Id == recoveryId);
                if (entry != null)
                    await entry.ReloadAsync();
            }

            return rows > 0;
        }

        public async Task<int> SetOptionsStatusAsync(Guid recoveryId, RecoveryOptionStatus from, RecoveryOptionStatus to)
        {
            var rows = await _context.RecoveryOptions
                .Where(o => o.RecoveryId == recoveryId && o.Status == from)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, to));

            await ReloadOptionsAsync(recoveryId);
            return rows;
        }

        public async Task<bool> TrySelectOptionAsync(Guid recoveryId, Guid optionId)
        {
            var rows = await _context.RecoveryOptions
                .Where(o => o.Id == optionId && o.RecoveryId == recoveryId && o.Status == RecoveryOptionStatus.Available)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, RecoveryOptionStatus.Selected));

            if (rows > 0)
                await ReloadOptionsAsync(recoveryId);

            return rows > 0;
        }

        public async Task RejectOtherOptionsAsync(Guid recoveryId, Guid selectedOptionId)
        {
            await _context.RecoveryOptions
                .Where(o => o.RecoveryId == recoveryId && o.Id != selectedOptionId && o.Status == RecoveryOptionStatus.Available)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, RecoveryOptionStatus.Rejected));

            await ReloadOptionsAsync(recoveryId);
        }

        public async Task<IReadOnlyList<BookingRecoveries>> GetResolvedSinceAsync(
            DateTime sinceUtc, IReadOnlyCollection<BookingRecoveryStatus> statuses)
        {
            var allowed = statuses.ToArray();

            return await _context.BookingRecoveries
                .AsNoTracking()
                .Include(r => r.Booking)
                .Include(r => r.RecoveryOptions)
                .Where(r => allowed.Contains(r.Status) &&
                            r.ResolvedAt != null && r.ResolvedAt >= sinceUtc)
                .OrderByDescending(r => r.ResolvedAt)
                .Take(500)
                .ToListAsync();
        }

        public Task<bool> HasUnresolvedPaymentsAsync(Guid recoveryId)
        {
            return _context.Payments.AnyAsync(payment =>
                !payment.RecoveryHandled
                && payment.RecoveryOptionId.HasValue
                && _context.RecoveryOptions.Any(option =>
                    option.Id == payment.RecoveryOptionId.Value
                    && option.RecoveryId == recoveryId));
        }

        public async Task<bool> MarkOptionUnavailableAsync(Guid optionId)
        {
            var rows = await _context.RecoveryOptions
                .Where(o => o.Id == optionId
                    && (o.Status == RecoveryOptionStatus.Available || o.Status == RecoveryOptionStatus.Selected))
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, RecoveryOptionStatus.Unavailable));

            var entry = _context.ChangeTracker.Entries<RecoveryOptions>().FirstOrDefault(e => e.Entity.Id == optionId);
            if (entry != null)
                await entry.ReloadAsync();

            return rows > 0;
        }

        private async Task ReloadOptionsAsync(Guid recoveryId)
        {
            var entries = _context.ChangeTracker.Entries<RecoveryOptions>()
                .Where(e => e.Entity.RecoveryId == recoveryId)
                .ToList();

            foreach (var entry in entries)
                await entry.ReloadAsync();
        }

        private IQueryable<BookingRecoveries> RecoveryQuery()
        {
            return _context.BookingRecoveries
                .Include(recovery => recovery.Booking)
                .Include(recovery => recovery.RecoveryOptions)
                    .ThenInclude(option => option.Field)
                        .ThenInclude(field => field!.SportCenter)
                .Include(recovery => recovery.RecoveryOptions)
                    .ThenInclude(option => option.RecoveryOptionSlots)
                        .ThenInclude(optionSlot => optionSlot.Slot);
        }
    }
}
