using Microsoft.EntityFrameworkCore;
using SportManagement.Data;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;

namespace SportManagement.Repositories.Implements
{
    public class BookingRepository : IBookingRepository
    {
        private readonly AppDbContext _context;

        public BookingRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<Bookings?> GetByIdAsync(Guid id)
        {
            return await _context.Bookings
                .Include(b => b.Field)
                    .ThenInclude(f => f!.SportCenter)
                .Include(b => b.BookingSlots)
                    .ThenInclude(bs => bs.Slot)
                .Include(b => b.BookingServices)
                    .ThenInclude(bs => bs.Service)
                .Include(b => b.Payments)
                .Include(b => b.BookingRecoveries.Where(r => r.Status == BookingRecoveryStatus.Pending || r.Status == BookingRecoveryStatus.OptionsAvailable || r.Status == BookingRecoveryStatus.AwaitingUserConfirmation || r.Status == BookingRecoveryStatus.Failed))
                .FirstOrDefaultAsync(b => b.Id == id);
        }

        public async Task<Bookings?> GetByIdWithBookingSlotsNoTrackingAsync(Guid id)
        {
            return await _context.Bookings
                .Include(b => b.BookingSlots)
                .AsNoTracking()
                .FirstOrDefaultAsync(b => b.Id == id);
        }

        public async Task<(IEnumerable<Bookings> Items, int TotalCount)> GetByUserIdAsync(Guid userId, int pageNumber, int pageSize)
        {
            ValidatePagination(pageNumber, pageSize);
            var query = _context.Bookings
                .Where(b => b.UserId == userId)
                .Include(b => b.Field)
                    .ThenInclude(f => f!.SportCenter)
                .Include(b => b.BookingSlots)
                    .ThenInclude(bs => bs.Slot)
                .Include(b => b.BookingServices)
                    .ThenInclude(bs => bs.Service)
                .Include(b => b.Payments)
                .Include(b => b.BookingRecoveries.Where(r => r.Status == BookingRecoveryStatus.Pending || r.Status == BookingRecoveryStatus.OptionsAvailable || r.Status == BookingRecoveryStatus.AwaitingUserConfirmation || r.Status == BookingRecoveryStatus.Failed))
                .AsNoTracking();
            var totalCount = await query.CountAsync();
            var items = await query
                .OrderByDescending(b => b.CreatedAt)
                .ThenBy(b => b.Id)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();
            return (items, totalCount);
        }

        public async Task<IEnumerable<Bookings>> GetByFieldAndDateAsync(Guid fieldId, DateOnly bookingDate, IEnumerable<BookingStatus> statuses)
        {
            var statusValues = statuses.ToList();
            return await _context.Bookings
                .Where(b => b.FieldId == fieldId && b.BookingDate == bookingDate && statusValues.Contains(b.Status))
                .Include(b => b.BookingSlots)
                    .ThenInclude(bs => bs.Slot)
                .Include(b => b.BookingServices)
                    .ThenInclude(bs => bs.Service)
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task<IEnumerable<Bookings>> GetUpcomingConfirmedByFieldAsync(Guid fieldId, DateOnly fromDate)
        {
            return await _context.Bookings
                .Where(b => b.FieldId == fieldId && b.BookingDate >= fromDate && b.Status == BookingStatus.Confirmed)
                .OrderBy(b => b.BookingDate)
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task<(IEnumerable<Bookings> Items, int TotalCount)> GetAllAsync(int pageNumber, int pageSize)
        {
            ValidatePagination(pageNumber, pageSize);
            var query = _context.Bookings
                .Include(b => b.Field)
                .Include(b => b.BookingSlots)
                    .ThenInclude(bs => bs.Slot)
                .Include(b => b.BookingServices)
                    .ThenInclude(bs => bs.Service)
                .Include(b => b.Payments)
                .AsNoTracking();
            var totalCount = await query.CountAsync();
            var items = await query
                .OrderByDescending(b => b.CreatedAt)
                .ThenBy(b => b.Id)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();
            return (items, totalCount);
        }

        public async Task AddAsync(Bookings booking)
        {
            await _context.Bookings.AddAsync(booking);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(Bookings booking)
        {
            _context.Bookings.Update(booking);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var booking = await _context.Bookings.FirstOrDefaultAsync(b => b.Id == id);
            if (booking == null)
                return;
            _context.Bookings.Remove(booking);
            await _context.SaveChangesAsync();
        }
        public async Task<List<Bookings>> GetUpcomingConfirmedWithDetailsAsync(Guid fieldId, DateTime now)
        {
            var today = DateOnly.FromDateTime(now);
            var time = TimeOnly.FromDateTime(now);
            return await _context.Bookings
                .Include(b => b.Field).ThenInclude(f => f!.SportCenter)
                .Include(b => b.BookingSlots).ThenInclude(bs => bs.Slot)
                .Include(b => b.BookingServices)
                .Where(b => b.FieldId == fieldId
                         && b.Status == BookingStatus.Confirmed
                         && b.BookingDate.HasValue
                         && (b.BookingDate.Value > today
                             || (b.BookingDate.Value == today
                                 && b.BookingSlots.Any(bs => bs.Slot != null && bs.Slot.EndTime.HasValue && bs.Slot.EndTime.Value > time))))
                .OrderBy(b => b.BookingDate)
                .ToListAsync();
        }
        public async Task<bool> HasUpcomingConfirmedBookingsByUserAsync(Guid userId, DateTime now)
        {
            var today = DateOnly.FromDateTime(now);
            var time = TimeOnly.FromDateTime(now);
            return await _context.Bookings.AnyAsync(b =>
                b.UserId == userId &&
                b.Status == BookingStatus.Confirmed &&
                (b.BookingDate > today ||
                 (b.BookingDate == today && b.BookingSlots.Any(bs => bs.Slot!.EndTime > time))));
        }

        public async Task<bool> TryCancelAsync(Guid bookingId, IReadOnlyCollection<BookingStatus> allowedStatuses, string reason, DateTime cancelledAt)
        {
            ArgumentNullException.ThrowIfNull(allowedStatuses);
            var allowed = allowedStatuses.ToArray();
            if (allowed.Length == 0)
                return false;
            var rows = await _context.Bookings
                .Where(booking => booking.Id == bookingId && allowed.Contains(booking.Status))
                .ExecuteUpdateAsync(update => update
                    .SetProperty(booking => booking.Status, BookingStatus.Cancelled)
                    .SetProperty(booking => booking.CancelledAt, cancelledAt)
                    .SetProperty(booking => booking.CancellationReason, reason));
            if (rows > 0)
            {
                var entry = _context.ChangeTracker.Entries<Bookings>()
                    .FirstOrDefault(candidate => candidate.Entity.Id == bookingId);
                if (entry != null)
                    await entry.ReloadAsync();
            }
            return rows > 0;
        }

        public async Task<bool> TryMarkRecoveryRequiredAsync(Guid bookingId)
        {
            var rows = await _context.Bookings
                .Where(booking => booking.Id == bookingId && booking.Status == BookingStatus.Confirmed)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(booking => booking.Status, BookingStatus.RecoveryRequired));
            if (rows > 0)
            {
                var entry = _context.ChangeTracker.Entries<Bookings>().FirstOrDefault(candidate => candidate.Entity.Id == bookingId);
                if (entry != null)
                    await entry.ReloadAsync();
            }
            return rows > 0;
        }

        public async Task<bool> TryMoveToFieldAsync(Guid bookingId, Guid expectedFieldId, Guid newFieldId, decimal priceDifference, IReadOnlyCollection<BookingStatus> allowedStatuses)
        {
            ArgumentNullException.ThrowIfNull(allowedStatuses);
            var allowed = allowedStatuses.ToArray();
            if (allowed.Length == 0)
                return false;
            var rows = await _context.Bookings
                .Where(booking => booking.Id == bookingId && booking.FieldId == expectedFieldId && allowed.Contains(booking.Status))
                .ExecuteUpdateAsync(update => update
                    .SetProperty(booking => booking.FieldId, newFieldId)
                    .SetProperty(booking => booking.TotalPrice, booking => booking.TotalPrice + priceDifference)
                    .SetProperty(booking => booking.Status, booking => booking.Status == BookingStatus.RecoveryRequired ? BookingStatus.Confirmed : booking.Status));
            if (rows > 0)
            {
                var entry = _context.ChangeTracker.Entries<Bookings>().FirstOrDefault(candidate => candidate.Entity.Id == bookingId);
                if (entry != null)
                    await entry.ReloadAsync();
            }
            return rows > 0;
        }
        public async Task<bool> HasUnfinishedActivityByUserAsync(Guid userId)
        {
            var openRecovery = new[] { BookingRecoveryStatus.Pending, BookingRecoveryStatus.OptionsAvailable, BookingRecoveryStatus.AwaitingUserConfirmation };
            return await _context.Bookings.AnyAsync(b => b.UserId == userId && b.Status == BookingStatus.Pending) || await _context.Payments.AnyAsync(p => p.Booking!.UserId == userId && p.Status == PaymentStatus.Pending) || await _context.BookingRecoveries.AnyAsync(r => r.Booking!.UserId == userId && openRecovery.Contains(r.Status));
        }

        private static void ValidatePagination(int pageNumber, int pageSize)
        {
            if (pageNumber < 1)
                throw new ArgumentOutOfRangeException(nameof(pageNumber), "Page number must be at least 1");
            if (pageSize < 1 || pageSize > 100)
                throw new ArgumentOutOfRangeException(nameof(pageSize), "Page size must be between 1 and 100");
        }
    }
}