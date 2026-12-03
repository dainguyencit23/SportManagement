using Microsoft.EntityFrameworkCore;
using SportManagement.Data;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;

namespace SportManagement.Repositories.Implements
{
    public class HoldSlotRepository : IHoldSlotRepository
    {
        private readonly AppDbContext _context;

        public HoldSlotRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<HoldSlot?> GetByIdAsync(Guid id)
        {
            return await _context.HoldSlots
                .Include(h => h.User)
                .Include(h => h.Field)
                .Include(h => h.TimeSlots)
                    .ThenInclude(d => d.TimeSlot)
                .FirstOrDefaultAsync(h => h.Id == id);
        }

        // ADDED: Loads hold details without tracking for read-only service operations.
        /// <summary>Gets a hold and its slot details without tracking.</summary>
        public async Task<HoldSlot?> GetByIdNoTrackingAsync(Guid id)
        {
            return await _context.HoldSlots
                .Include(h => h.TimeSlots)
                    .ThenInclude(d => d.TimeSlot)
                .AsNoTracking()
                .FirstOrDefaultAsync(h => h.Id == id);
        }

        public async Task<IEnumerable<HoldSlot>> GetActiveByUserIdAsync(Guid userId, DateTime currentTime)
        {
            return await _context.HoldSlots
                .Where(h => h.UserId == userId && h.Status == HoldSlotStatus.Active && h.ExpiresAt > currentTime)
                .Include(h => h.Field)
                .Include(h => h.TimeSlots)
                    .ThenInclude(d => d.TimeSlot)
                .OrderBy(h => h.ExpiresAt)
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task<IEnumerable<HoldSlot>> GetActiveByFieldAndDateAsync(Guid fieldId, DateOnly bookingDate, DateTime currentTime)
        {
            return await _context.HoldSlots
                .Where(h => h.FieldId == fieldId && h.BookingDate == bookingDate && h.Status == HoldSlotStatus.Active && h.ExpiresAt > currentTime)
                .Include(h => h.TimeSlots)
                    .ThenInclude(d => d.TimeSlot)
                .OrderBy(h => h.ExpiresAt)
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task<IEnumerable<HoldSlot>> GetExpiredAsync(DateTime currentTime)
        {
            return await _context.HoldSlots
                .Where(h => h.Status == HoldSlotStatus.Active && h.ExpiresAt <= currentTime)
                .OrderBy(h => h.ExpiresAt)
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task<bool> HasActiveHoldAsync(Guid fieldId, Guid timeSlotId, DateOnly bookingDate, DateTime currentTime)
        {
            return await _context.HoldSlotDetails
                .AnyAsync(d => d.TimeSlotId == timeSlotId
                    && d.HoldSlot != null
                    && d.HoldSlot.FieldId == fieldId
                    && d.HoldSlot.BookingDate == bookingDate
                    && d.HoldSlot.Status == HoldSlotStatus.Active
                    && d.HoldSlot.ExpiresAt > currentTime);
        }

        public async Task<Dictionary<Guid, HashSet<Guid>>> GetActiveHeldSlotIdsByFieldsAsync(
            IReadOnlyCollection<Guid> fieldIds, DateOnly bookingDate, DateTime currentTime)
        {
            ArgumentNullException.ThrowIfNull(fieldIds);

            var fields = fieldIds.Distinct().ToArray();
            if (fields.Length == 0)
                return new Dictionary<Guid, HashSet<Guid>>();

            var held = await _context.HoldSlotDetails
                .Where(detail =>
                    detail.HoldSlot != null &&
                    fields.Contains(detail.HoldSlot.FieldId) &&
                    detail.HoldSlot.BookingDate == bookingDate &&
                    detail.HoldSlot.Status == HoldSlotStatus.Active &&
                    detail.HoldSlot.ExpiresAt > currentTime)
                .Select(detail => new { detail.HoldSlot!.FieldId, detail.TimeSlotId })
                .ToListAsync();

            return held
                .GroupBy(slot => slot.FieldId)
                .ToDictionary(group => group.Key, group => group.Select(slot => slot.TimeSlotId).ToHashSet());
        }

        public async Task AddAsync(HoldSlot holdSlot)
        {
            await _context.HoldSlots.AddAsync(holdSlot);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(HoldSlot holdSlot)
        {
            _context.HoldSlots.Update(holdSlot);
            await _context.SaveChangesAsync();
        }
    }
}
