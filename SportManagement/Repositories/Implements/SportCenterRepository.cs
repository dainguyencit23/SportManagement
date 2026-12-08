using Microsoft.EntityFrameworkCore;
using SportManagement.Data;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;

namespace SportManagement.Repositories.Implements
{
    public class SportCenterRepository : ISportCenterRepository
    {
        private readonly AppDbContext _context;

        public SportCenterRepository(AppDbContext context)
        {
            _context = context;
        }

        private static IQueryable<SportCenterListItem> ToListItems(IQueryable<SportCenters> query)
        {
            return query.Select(sc => new SportCenterListItem(sc, sc.Images.Select(i => i.ImageUrl).FirstOrDefault(), sc.Reviews.Average(r => (double?)r.Rating), sc.Reviews.Count(), sc.Fields.Where(f => f.Status == FieldStatus.Active).Min(f => f.PricePerSlot), sc.Fields.Where(f => f.Status == FieldStatus.Active).Select(f => f.FieldType).Distinct().ToList()));
        }

        public async Task<SportCenters?> GetByIdAsync(Guid id)
        {
            return await _context.SportCenters
                .Include(sc => sc.Images)
                .FirstOrDefaultAsync(sc => sc.Id == id && sc.Status == SportCenterStatus.Active);
        }

        public async Task<SportCenters?> GetActiveDetailAsync(Guid id)
        {
            return await _context.SportCenters
                .Include(sc => sc.Images)
                .Include(sc => sc.Fields.Where(f => f.Status != FieldStatus.Inactive))
                .AsNoTracking()
                .FirstOrDefaultAsync(sc => sc.Id == id && sc.Status == SportCenterStatus.Active);
        }

        public async Task<(IEnumerable<SportCenterListItem> Items, int TotalCount)> SearchActiveAsync(string? keyword, int pageNumber, int pageSize, string? fieldType = null)
        {
            ValidatePagination(ref pageNumber, ref pageSize);
            var query = _context.SportCenters
                .AsNoTracking()
                .Where(sc => sc.Status == SportCenterStatus.Active);
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var k = keyword.Trim();
                query = query.Where(sc => sc.CenterName.Contains(k) || sc.Address.Contains(k));
            }
            if (!string.IsNullOrWhiteSpace(fieldType))
            {
                var type = fieldType.Trim();
                query = query.Where(sc => sc.Fields.Any(f => f.Status == FieldStatus.Active && f.FieldType == type));
            }
            var totalCount = await query.CountAsync();
            var items = await ToListItems(query.OrderByDescending(sc => sc.CreatedAt))
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();
            return (items, totalCount);
        }

        public async Task<IEnumerable<SportCenterListItem>> GetByOwnerAsync(Guid ownerId)
        {
            var query = _context.SportCenters
                .AsNoTracking()
                .Where(sc => sc.OwnerId == ownerId && sc.Status != SportCenterStatus.Inactive)
                .OrderByDescending(sc => sc.CreatedAt);
            return await ToListItems(query).ToListAsync();
        }

        public async Task<SportCenters?> GetOwnerDetailAsync(Guid id, Guid ownerId)
        {
            return await _context.SportCenters
                .Include(sc => sc.Images)
                .Include(sc => sc.Fields.Where(f => f.Status != FieldStatus.Inactive))
                .AsNoTracking()
                .FirstOrDefaultAsync(sc => sc.Id == id && sc.OwnerId == ownerId && sc.Status != SportCenterStatus.Inactive);
        }

        public async Task<SportCenters?> GetByIdAndOwnerAsync(Guid id, Guid ownerId)
        {
            return await _context.SportCenters
                .Include(sc => sc.Images)
                .FirstOrDefaultAsync(sc => sc.Id == id && sc.OwnerId == ownerId && sc.Status != SportCenterStatus.Inactive);
        }

        public async Task<(IEnumerable<SportCenters> Items, int TotalCount)> SearchForAdminAsync(string? keyword, SportCenterStatus? status, int pageNumber, int pageSize)
        {
            ValidatePagination(ref pageNumber, ref pageSize);
            IQueryable<SportCenters> query = _context.SportCenters
                 .Include(sc => sc.Owner)
                 .AsNoTracking()
                 .Where(sc => sc.Status != SportCenterStatus.Inactive);
            if (status.HasValue)
                query = query.Where(sc => sc.Status == status.Value);
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var k = keyword.Trim();
                query = query.Where(sc => sc.CenterName.Contains(k) || sc.Address.Contains(k));
            }
            var totalCount = await query.CountAsync();
            var items = await query
                .OrderByDescending(sc => sc.CreatedAt)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();
            return (items, totalCount);
        }

        public async Task<SportCenters?> GetByIdForAdminAsync(Guid id)
        {
            return await _context.SportCenters
                .Include(sc => sc.Owner)
                .Include(sc => sc.Images)
                .Include(sc => sc.Fields)
                .FirstOrDefaultAsync(sc => sc.Id == id);
        }

        public async Task AddAsync(SportCenters center)
        {
            await _context.SportCenters.AddAsync(center);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(SportCenters center)
        {
            var existingCenter = await _context.SportCenters.FirstOrDefaultAsync(sc => sc.Id == center.Id);
            if (existingCenter == null)
                throw new KeyNotFoundException("Sport center not found");
            existingCenter.CenterName = center.CenterName;
            existingCenter.Address = center.Address;
            existingCenter.Description = center.Description;
            await _context.SaveChangesAsync();
        }

        public async Task<bool> DeleteAsync(Guid id, Guid ownerId)
        {
            var center = await _context.SportCenters
                .FirstOrDefaultAsync(sc => sc.Id == id && sc.OwnerId == ownerId && sc.Status != SportCenterStatus.Inactive && sc.Status != SportCenterStatus.Suspended);
            if (center == null)
                return false;
            if (await HasUpcomingConfirmedBookingsAsync(id))
                return false;
            center.Status = SportCenterStatus.Inactive;
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> UnsuspendAsync(Guid id)
        {
            var sportCenter = await _context.SportCenters
                .FirstOrDefaultAsync(sc => sc.Id == id && sc.Status == SportCenterStatus.Suspended);
            if (sportCenter == null) return false;
            sportCenter.Status = SportCenterStatus.Active;
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<Dictionary<Guid, (double? Average, int Count)>> GetRatingsAsync(IEnumerable<Guid> sportCenterIds)
        {
            var ids = sportCenterIds.Distinct().ToList();
            if (ids.Count == 0) return new();
            var rows = await _context.Reviews.AsNoTracking()
                .Where(r => ids.Contains(r.SportCenterId))
                .GroupBy(r => r.SportCenterId)
                .Select(g => new { Id = g.Key, Average = (double?)g.Average(r => r.Rating), Count = g.Count() })
                .ToListAsync();
            return rows.ToDictionary(x => x.Id, x => (x.Average, x.Count));
        }


        public async Task<SportCenterImages?> GetImageAsync(Guid imageId, Guid sportCenterId)
        {
            return await _context.SportCenterImages.FirstOrDefaultAsync(i => i.Id == imageId && i.SportCenterId == sportCenterId);
        }

        public async Task AddImageAsync(SportCenterImages image)
        {
            await _context.SportCenterImages.AddAsync(image);
            await _context.SaveChangesAsync();
        }

        public async Task AddImagesAsync(IEnumerable<SportCenterImages> images)
        {
            await _context.SportCenterImages.AddRangeAsync(images);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateImageAsync(SportCenterImages image)
        {
            _context.SportCenterImages.Update(image);
            await _context.SaveChangesAsync();
        }

        public async Task<bool> DeleteImageAsync(Guid imageId, Guid sportCenterId)
        {
            var image = await _context.SportCenterImages.FirstOrDefaultAsync(i => i.Id == imageId && i.SportCenterId == sportCenterId);
            if (image == null)
                return false;
            _context.SportCenterImages.Remove(image);
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<(double? Average, int Count)> GetRatingAsync(Guid sportCenterId)
        {
            var stats = await _context.Reviews
                .AsNoTracking()
                .Where(r => r.SportCenterId == sportCenterId)
                .GroupBy(r => r.SportCenterId)
                .Select(g => new { Average = (double?)g.Average(r => r.Rating), Count = g.Count() })
                .FirstOrDefaultAsync();
            return stats == null ? (null, 0) : (stats.Average, stats.Count);
        }
        public async Task<bool> HasUpcomingConfirmedBookingsAsync(Guid sportCenterId)
        {
            var now = DateTime.UtcNow.AddHours(7);
            var today = DateOnly.FromDateTime(now);
            var nowTime = TimeOnly.FromDateTime(now);
            return await _context.Bookings
                .AsNoTracking()
                .AnyAsync(b =>
                    b.Field != null &&
                    b.Field.SportCenterId == sportCenterId &&
                    b.Status == BookingStatus.Confirmed &&
                    b.BookingDate.HasValue &&
                    (
                        b.BookingDate.Value > today ||
                        (
                            b.BookingDate.Value == today &&
                            b.BookingSlots.Any(bs =>
                                bs.Slot != null &&
                                bs.Slot.EndTime.HasValue &&
                                bs.Slot.EndTime.Value > nowTime)
                        )
                    ));
        }

        public async Task<IReadOnlyList<Guid>?> SuspendAsync(Guid id, string reason)
        {
            await using var tx = await _context.Database.BeginTransactionAsync();
            var center = await _context.SportCenters.FirstOrDefaultAsync(sc => sc.Id == id && sc.Status == SportCenterStatus.Active);
            if (center == null) return null;
            center.Status = SportCenterStatus.Suspended;
            var nowUtc = DateTime.UtcNow;
            var nowLocal = nowUtc.AddHours(7);
            var today = DateOnly.FromDateTime(nowLocal);
            var nowTime = TimeOnly.FromDateTime(nowLocal);
            var bookings = await _context.Bookings
                .Where(b => b.Field != null && b.Field.SportCenterId == id
                         && (b.Status == BookingStatus.Confirmed
                             || b.Status == BookingStatus.RecoveryRequired)
                         && b.BookingDate.HasValue
                         && (b.BookingDate.Value > today
                             || (b.BookingDate.Value == today
                                 && b.BookingSlots.Any(bs => bs.Slot != null && bs.Slot.EndTime.HasValue
                                                          && bs.Slot.EndTime.Value > nowTime))))
                .ToListAsync();
            var ids = bookings.Select(b => b.Id).ToList();
            foreach (var b in bookings)
            {
                b.Status = BookingStatus.Cancelled;
                b.CancelledAt = nowUtc;
                b.CancellationReason = reason;
            }
            var openRecovery = new[] { BookingRecoveryStatus.Pending, BookingRecoveryStatus.OptionsAvailable, BookingRecoveryStatus.AwaitingUserConfirmation };
            var recoveries = await _context.BookingRecoveries
                .Where(r => ids.Contains(r.BookingId) && openRecovery.Contains(r.Status))
                .ToListAsync();
            foreach (var r in recoveries)
            {
                r.Status = BookingRecoveryStatus.Cancelled;
                r.ResolvedAt = nowUtc;
            }
            var recoveryIds = recoveries.Select(r => r.Id).ToList();
            var options = await _context.RecoveryOptions
                .Where(o => recoveryIds.Contains(o.RecoveryId) && o.Status == RecoveryOptionStatus.Available)
                .ToListAsync();
            foreach (var o in options)
                o.Status = RecoveryOptionStatus.Expired;
            await _context.SaveChangesAsync();
            await tx.CommitAsync();
            return ids;
        }
        private static void ValidatePagination(ref int pageNumber, ref int pageSize)
        {
            if (pageNumber < 1)
                throw new ArgumentOutOfRangeException(nameof(pageNumber), "Page number must be at least 1");
            if (pageSize < 1 || pageSize > 100)
                throw new ArgumentOutOfRangeException(nameof(pageSize), "Page size must be between 1 and 100");
        }
    }
}