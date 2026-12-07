using Microsoft.EntityFrameworkCore;
using SportManagement.Data;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Extensions;

namespace SportManagement.Repositories.Implements
{
    public class FieldRepository : IFieldRepository
    {
        private readonly AppDbContext _context;

        public FieldRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<Fields?> GetByIdAsync(Guid id)
        {
            return await _context.Fields
                .Include(f => f.SportCenter)
                .FirstOrDefaultAsync(f => f.Id == id);
        }

        public async Task<Fields?> GetByIdWithCenterNoTrackingAsync(Guid id)
        {
            return await _context.Fields
                .Include(f => f.SportCenter)
                .AsNoTracking()
                .FirstOrDefaultAsync(f => f.Id == id);
        }

        public async Task<Fields?> GetByIdAndOwnerAsync(Guid id, Guid ownerId)
        {
            return await _context.Fields
                .Include(f => f.SportCenter)
                .FirstOrDefaultAsync(f =>
                    f.Id == id &&
                    f.SportCenter!.OwnerId == ownerId);
        }

        public async Task<IEnumerable<Fields>> GetByCenterAsync(Guid sportCenterId)
        {
            return await _context.Fields
                .AsNoTracking()
                .Where(f => f.SportCenterId == sportCenterId)
                .OrderBy(f => f.FieldName)
                .ThenBy(f => f.Id)
                .ToListAsync();
        }

        public async Task<(IEnumerable<Fields> Items, int TotalCount)> GetActiveBySportCenterIdAsync(Guid sportCenterId, int pageNumber, int pageSize, string? fieldType = null)
        {
            ValidatePagination(ref pageNumber, ref pageSize);
            var query = _context.Fields
                .Where(f =>
                    f.SportCenterId == sportCenterId &&
                    f.Status == FieldStatus.Active &&
                    f.SportCenter!.Status == SportCenterStatus.Active)
                .AsNoTracking();

            if (!string.IsNullOrWhiteSpace(fieldType))
                query = query.Where(f => f.FieldType == fieldType);
            var totalCount = await query.CountAsync();
            var items = await query
                .OrderBy(f => f.FieldName)
                .ThenBy(f => f.Id)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();
            return (items, totalCount);
        }

        public async Task<(IEnumerable<Fields> Items, int TotalCount)> GetActiveAsync(int pageNumber, int pageSize, string? fieldType = null)
        {
            ValidatePagination(ref pageNumber, ref pageSize);
            var query = _context.Fields
                .Where(f =>
                    f.Status == FieldStatus.Active &&
                    f.SportCenter!.Status == SportCenterStatus.Active)
                .Include(f => f.SportCenter)
                .AsNoTracking();
            if (!string.IsNullOrWhiteSpace(fieldType))
                query = query.Where(f => f.FieldType == fieldType);
            var totalCount = await query.CountAsync();
            var items = await query
                .OrderBy(f => f.FieldName)
                .ThenBy(f => f.Id)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();
            return (items, totalCount);
        }

        public async Task<bool> NameExistsAsync(Guid sportCenterId, string fieldName, Guid? excludeFieldId = null)
        {
            return await _context.Fields.AnyAsync(f =>
                f.SportCenterId == sportCenterId &&
                f.Status != FieldStatus.Inactive &&
                f.FieldName == fieldName && (!excludeFieldId.HasValue || f.Id != excludeFieldId.Value));
        }

        public async Task<bool> HasUpcomingConfirmedBookingsAsync(Guid fieldId)
        {
            var now = AppTime.Now;
            var today = DateOnly.FromDateTime(now);
            var time = TimeOnly.FromDateTime(now);
            return await _context.Bookings.AnyAsync(b =>
                b.FieldId == fieldId &&
                b.Status == BookingStatus.Confirmed &&
                (b.BookingDate > today ||
                 (b.BookingDate == today &&
                  b.BookingSlots.Any(bs => bs.Slot!.EndTime > time))));
        }

        public async Task AddAsync(Fields field)
        {
            await _context.Fields.AddAsync(field);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(Fields field)
        {
            _context.Entry(field).State = EntityState.Modified;
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var field = await _context.Fields.FirstOrDefaultAsync(f => f.Id == id);
            if (field == null)
                return;
            field.Status = FieldStatus.Inactive;
            await _context.SaveChangesAsync();
        }

        public async Task<List<Fields>> GetRecoveryCandidatesAsync(string fieldType, DateOnly bookingDate, List<Guid> slotIds, Guid excludeFieldId, DateTime utcNow, RecoverySearchArea area, Guid originSportCenterId, string? originWardCode, string? originProvinceCode)
        {
            var query = _context.Fields.AsNoTracking().Include(f => f.SportCenter).AsQueryable();
            query = area switch
            {
                RecoverySearchArea.SameCenter => query.Where(f => f.SportCenterId == originSportCenterId),
                RecoverySearchArea.SameWard when originWardCode != null => query.Where(f =>
                    f.SportCenterId != originSportCenterId && f.SportCenter!.WardCode == originWardCode),
                RecoverySearchArea.SameProvince when originProvinceCode != null => query.Where(f =>
                    f.SportCenterId != originSportCenterId
                    && f.SportCenter!.WardCode != originWardCode
                    && f.SportCenter.Ward != null
                    && f.SportCenter.Ward.ProvinceCode == originProvinceCode),
                _ => query.Where(_ => false)
            };

            return await query
                .Where(f => f.Id != excludeFieldId
                         && f.Status == FieldStatus.Active
                         && f.SportCenter!.Status == SportCenterStatus.Active
                         && f.FieldType == fieldType
                         && !f.Bookings.Any(b => b.BookingDate == bookingDate
                                && (b.Status == BookingStatus.Pending
                                    || b.Status == BookingStatus.Confirmed
                                    || b.Status == BookingStatus.RecoveryRequired)
                                && b.BookingSlots.Any(bs => slotIds.Contains(bs.SlotId)))
                         && !f.HoldSlots.Any(h => h.BookingDate == bookingDate
                                && h.Status == HoldSlotStatus.Active
                                && h.ExpiresAt > utcNow
                                && h.TimeSlots.Any(d => slotIds.Contains(d.TimeSlotId))))
                .ToListAsync();
        }

        private static void ValidatePagination(ref int pageNumber, ref int pageSize)
        {
            if (pageNumber < 1)
                throw new ArgumentOutOfRangeException(nameof(pageNumber), "Page number must be at least 1.");
            if (pageSize < 1 || pageSize > 100)
                throw new ArgumentOutOfRangeException(nameof(pageSize), "Page size must be between 1 and 100.");
        }
    }
}