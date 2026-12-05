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
                .OrderBy(bs => bs.Slot!.StartTime)
                .ThenBy(bs => bs.SlotId)
                .AsNoTracking()
                .ToListAsync();
        }
        public async Task<IEnumerable<Guid>> GetBookedSlotIdsAsync(Guid fieldId, DateOnly bookingDate, IEnumerable<BookingStatus> statuses, Guid? excludedBookingId = null)
        {
            var statusValues = statuses.ToList();

            return await _context.BookingSlots
                .Where(bs => bs.Booking != null
                    && bs.Booking.FieldId == fieldId
                    && bs.Booking.BookingDate == bookingDate
                    && statusValues.Contains(bs.Booking.Status)
                    && (!excludedBookingId.HasValue || bs.BookingId != excludedBookingId.Value))
                .Select(bs => bs.SlotId)
                .Distinct()
                .ToListAsync();
        }

        public async Task<Dictionary<Guid, HashSet<Guid>>> GetBookedSlotIdsByFieldsAsync(
            IReadOnlyCollection<Guid> fieldIds, DateOnly bookingDate, IEnumerable<BookingStatus> statuses)
        {
            ArgumentNullException.ThrowIfNull(fieldIds);
            ArgumentNullException.ThrowIfNull(statuses);

            var fields = fieldIds.Distinct().ToArray();
            var statusValues = statuses.Distinct().ToArray();

            if (fields.Length == 0 || statusValues.Length == 0)
                return new Dictionary<Guid, HashSet<Guid>>();

            var booked = await _context.BookingSlots
                .Where(slot =>
                    slot.Booking != null &&
                    fields.Contains(slot.Booking.FieldId) &&
                    slot.Booking.BookingDate == bookingDate &&
                    statusValues.Contains(slot.Booking.Status))
                .Select(slot => new { slot.Booking!.FieldId, slot.SlotId })
                .ToListAsync();

            return booked
                .GroupBy(slot => slot.FieldId)
                .ToDictionary(group => group.Key, group => group.Select(slot => slot.SlotId).ToHashSet());
        }

        public async Task<BookingSlots?> GetByIdAsync(Guid id)
        {
            return await _context.BookingSlots
                .Include(bs => bs.Slot)
                .FirstOrDefaultAsync(bs => bs.Id == id);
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

        public async Task DeleteAsync(Guid id)
        {
            var bookingSlot = await _context.BookingSlots
                .FirstOrDefaultAsync(bs => bs.Id == id);
            if (bookingSlot == null)
                return;

            _context.BookingSlots.Remove(bookingSlot);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch
            {
                _context.Entry(bookingSlot).State = EntityState.Unchanged;
                throw;
            }
        }
    }
}