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

        // ADDED: Load an option with its parent recovery to verify booking ownership without tracking.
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
                     recovery.Status == BookingRecoveryStatus.AwaitingUserConfirmation));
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

        private IQueryable<BookingRecoveries> RecoveryQuery()
        {
            return _context.BookingRecoveries
                .Include(recovery => recovery.Booking)
                .Include(recovery => recovery.RecoveryOptions)
                    .ThenInclude(option => option.Field)
                        .ThenInclude(field => field.SportCenter)
                .Include(recovery => recovery.RecoveryOptions)
                    .ThenInclude(option => option.RecoveryOptionSlots)
                        .ThenInclude(optionSlot => optionSlot.Slot);
        }
    }
}
