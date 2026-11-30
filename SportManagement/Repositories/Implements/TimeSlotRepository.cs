using Microsoft.EntityFrameworkCore;
using SportManagement.Data;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;

namespace SportManagement.Repositories.Implements
{
    public class TimeSlotRepository : ITimeSlotRepository
    {
        private readonly AppDbContext _context;

        public TimeSlotRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<TimeSlots?> GetByIdAsync(Guid id)
        {
            return await _context.TimeSlots.FirstOrDefaultAsync(ts => ts.Id == id);
        }

        public async Task<IEnumerable<TimeSlots>> GetByIdsAsync(IEnumerable<Guid> ids)
        {
            var slotIds = ids.Distinct().ToList();
            if (slotIds.Count == 0)
                return Array.Empty<TimeSlots>();

            return await _context.TimeSlots
                .Where(ts => slotIds.Contains(ts.Id))
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task<IEnumerable<TimeSlots>> GetAllAsync()
        {
            return await _context.TimeSlots
                .OrderBy(ts => ts.StartTime)
                .ThenBy(ts => ts.EndTime)
                .ThenBy(ts => ts.Id)
                .AsNoTracking()
                .ToListAsync();
        }
    }
}
