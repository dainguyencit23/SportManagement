using Microsoft.EntityFrameworkCore;
using SportManagement.Data;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;

namespace SportManagement.Repositories.Implements
{
    public class BookingSlotRepository : IBookingSlotRepository
    {
        private readonly AppDbContext _context;

        public BookingSlotRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<BookingSlots>> GetByBookingIdAsync(Guid bookingId)
        {
            return await _context.BookingSlots
                .Where(bs => bs.BookingId == bookingId)
                .Include(bs => bs.Slot)
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task<IEnumerable<Guid>> GetBookedSlotIdsAsync(Guid fieldId, DateTime bookingDate, IEnumerable<BookingStatus> statuses)
        {
            var statusValues = statuses.ToList();

            return await _context.BookingSlots
                .Where(bs => bs.Booking != null && bs.Booking.FieldId == fieldId && bs.Booking.BookingDate == bookingDate && statusValues.Contains(bs.Booking.Status))
                .Select(bs => bs.SlotId)
                .ToListAsync();
        }

        public async Task<BookingSlots?> GetByIdAsync(Guid bookingId, Guid slotId)
        {
            return await _context.BookingSlots
                .Include(bs => bs.Slot)
                .FirstOrDefaultAsync(bs => bs.BookingId == bookingId && bs.SlotId == slotId);
        }

        public async Task AddAsync(BookingSlots bookingSlot)
        {
            await _context.BookingSlots.AddAsync(bookingSlot);
            await _context.SaveChangesAsync();
        }

        public async Task AddRangeAsync(IEnumerable<BookingSlots> bookingSlots)
        {
            await _context.BookingSlots.AddRangeAsync(bookingSlots);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid bookingId, Guid slotId)
        {
            var bookingSlot = await _context.BookingSlots
                .FirstOrDefaultAsync(bs => bs.BookingId == bookingId && bs.SlotId == slotId);
            if (bookingSlot == null)
                return;

            _context.BookingSlots.Remove(bookingSlot);
            await _context.SaveChangesAsync();
        }
    }
}
