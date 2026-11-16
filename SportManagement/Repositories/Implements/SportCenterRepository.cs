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
            return query.Select(sc => new SportCenterListItem(
                sc,
                sc.Images.Select(i => i.ImageUrl).FirstOrDefault(),
                sc.Reviews.Average(r => (double?)r.Rating),
                sc.Reviews.Count()));
        }

        // player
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

        public async Task<(IEnumerable<SportCenterListItem> Items, int TotalCount)> SearchActiveAsync(string? keyword, int pageNumber, int pageSize)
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

            var totalCount = await query.CountAsync();
            var items = await ToListItems(query.OrderByDescending(sc => sc.CreatedAt))
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        // owner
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

        // admin
        public async Task<IEnumerable<SportCenterListItem>> GetByAdminAsync()
        {
            var query = _context.SportCenters
                .AsNoTracking()
                .Where(sc => sc.Status != SportCenterStatus.Inactive)
                .OrderByDescending(sc => sc.CreatedAt);

            return await ToListItems(query).ToListAsync();
        }
        public async Task<IEnumerable<SportCenterListItem>> GetTrashByAdminAsync()
        {
            var query = _context.SportCenters
                .AsNoTracking()
                .Where(sc => sc.Status == SportCenterStatus.Inactive)
                .OrderByDescending(sc => sc.CreatedAt);

            return await ToListItems(query).ToListAsync();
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

        // owner - thêm, xóa, sửa
        public async Task AddAsync(SportCenters center)
        {
            await _context.SportCenters.AddAsync(center);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(SportCenters center)
        {
            _context.SportCenters.Update(center);
            await _context.SaveChangesAsync();
        }

        public async Task<bool> DeleteAsync(Guid id, Guid ownerId)
        {
            var center = await _context.SportCenters
                .FirstOrDefaultAsync(sc =>
                    sc.Id == id &&
                    sc.OwnerId == ownerId &&
                    sc.Status != SportCenterStatus.Inactive &&
                    sc.Status != SportCenterStatus.Suspended);

            if (center == null)
                return false;

            center.Status = SportCenterStatus.Inactive;

            await _context.SaveChangesAsync();

            return true;
        }

        // admin gỡ bỏ đình chỉ
        public async Task<bool> UnsuspendAsync(Guid id)
        {
            var sportCenter = await _context.SportCenters
                .FirstOrDefaultAsync(sc =>
                    sc.Id == id &&
                    sc.Status == SportCenterStatus.Suspended);

            if (sportCenter == null)
                return false;

            sportCenter.Status = SportCenterStatus.Active;

            await _context.SaveChangesAsync();

            return true;
        }

        // owner closed field
        public async Task<bool> CloseAsync(Guid id, Guid ownerId)
        {
            var sportCenter = await _context.SportCenters
                .FirstOrDefaultAsync(sc =>
                    sc.Id == id &&
                    sc.OwnerId == ownerId &&
                    sc.Status == SportCenterStatus.Active);

            if (sportCenter == null)
                return false;

            sportCenter.Status = SportCenterStatus.Closed;

            await _context.SaveChangesAsync();

            return true;
        }

        // owner gỡ bỏ closed
        public async Task<bool> ReactivateAsync(Guid id, Guid ownerId)
        {
            var sportCenter = await _context.SportCenters
                .FirstOrDefaultAsync(sc =>
                    sc.Id == id &&
                    sc.OwnerId == ownerId &&
                    sc.Status == SportCenterStatus.Closed);

            if (sportCenter == null)
                return false;

            sportCenter.Status = SportCenterStatus.Active;

            await _context.SaveChangesAsync();

            return true;
        }

        // images

        public async Task<SportCenterImages?> GetImageAsync(Guid imageId, Guid sportCenterId)
        {
            return await _context.SportCenterImages
                .FirstOrDefaultAsync(i => i.Id == imageId && i.SportCenterId == sportCenterId);
        }

        public async Task AddImageAsync(SportCenterImages image)
        {
            await _context.SportCenterImages.AddAsync(image);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteImageAsync(Guid imageId)
        {
            var image = await _context.SportCenterImages.FindAsync(imageId);
            if (image == null)
                return;
            _context.SportCenterImages.Remove(image);
            await _context.SaveChangesAsync();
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