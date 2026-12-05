using Microsoft.EntityFrameworkCore;
using SportManagement.Data;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using ServiceEntity = SportManagement.Models.Services;
namespace SportManagement.Repositories.Implements
{
    public class ServiceRepository : IServiceRepository
    {
        private readonly AppDbContext _context;

        public ServiceRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<ServiceEntity?> GetByIdAsync(Guid id)
        {
            return await _context.Services
                .Include(s => s.SportCenter)
                .Include(s => s.FieldServices)
                .FirstOrDefaultAsync(s => s.Id == id);
        }

        // ADDED: Bulk-load matching services, including inactive ones, without tracking.
        public async Task<IEnumerable<ServiceEntity>> GetByIdsAsync(IEnumerable<Guid> ids)
        {
            var serviceIds = ids.Distinct().ToList();
            if (serviceIds.Count == 0)
                return Array.Empty<ServiceEntity>();

            return await _context.Services
                .Where(service => serviceIds.Contains(service.Id))
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task<(IEnumerable<ServiceEntity> Items, int TotalCount)> GetActiveAsync(int pageNumber, int pageSize, Guid? sportCenterId = null)
        {
            ValidatePagination(ref pageNumber, ref pageSize);

            var query = _context.Services
                .Where(s => s.Status == ServiceStatus.Active && s.SportCenterId != null);

            if (sportCenterId.HasValue)
                query = query.Where(s => s.SportCenterId == sportCenterId.Value);

            var totalCount = await query.CountAsync();

            var items = await WithDetails(query)
                .OrderBy(s => s.ServiceName)
                .ThenBy(s => s.Id)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task<IEnumerable<ServiceEntity>> GetListAsync(ServiceStatus? status = null, string? keyword = null, Guid? sportCenterId = null)
        {
            var query = _context.Services.AsQueryable();

            if (status.HasValue)
                query = query.Where(s => s.Status == status.Value);

            if (sportCenterId.HasValue)
                query = query.Where(s => s.SportCenterId == sportCenterId.Value);

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var term = keyword.Trim();
                query = query.Where(s => s.ServiceName.Contains(term) || (s.SportCenter != null && s.SportCenter.CenterName.Contains(term)));
            }

            return await WithDetails(query)
                // Legacy global services (no center) go last.
                .OrderBy(s => s.SportCenterId == null ? 1 : 0)
                .ThenBy(s => s.SportCenter == null ? "" : s.SportCenter.CenterName)
                .ThenBy(s => s.ServiceName)
                .ThenBy(s => s.Id)
                .ToListAsync();
        }

        public async Task<IEnumerable<ServiceEntity>> GetByCenterAsync(Guid sportCenterId)
        {
            return await WithDetails(_context.Services.Where(s => s.SportCenterId == sportCenterId))
                .OrderBy(s => s.ServiceName)
                .ThenBy(s => s.Id)
                .ToListAsync();
        }

        public async Task<IEnumerable<ServiceEntity>> GetActiveForFieldAsync(Guid fieldId)
        {
            return await WithDetails(_context.Services
                    .Where(s => s.Status == ServiceStatus.Active && s.FieldServices.Any(fs => fs.FieldId == fieldId)))
                .OrderBy(s => s.ServiceName)
                .ThenBy(s => s.Id)
                .ToListAsync();
        }

        public async Task<HashSet<Guid>> GetLinkedServiceIdsAsync(Guid fieldId, IEnumerable<Guid> serviceIds)
        {
            var ids = serviceIds.Distinct().ToList();
            if (ids.Count == 0)
                return new HashSet<Guid>();

            var linked = await _context.FieldServices
                .Where(fs => fs.FieldId == fieldId && ids.Contains(fs.ServiceId))
                .Select(fs => fs.ServiceId)
                .ToListAsync();
            return linked.ToHashSet();
        }

        public async Task<HashSet<Guid>> GetFieldIdsInCenterAsync(Guid sportCenterId, IEnumerable<Guid> fieldIds)
        {
            var ids = fieldIds.Distinct().ToList();
            if (ids.Count == 0)
                return new HashSet<Guid>();

            var found = await _context.Fields
                .Where(f => f.SportCenterId == sportCenterId && f.Status != FieldStatus.Inactive && ids.Contains(f.Id))
                .Select(f => f.Id)
                .ToListAsync();
            return found.ToHashSet();
        }

        public async Task<bool> NameExistsAsync(Guid sportCenterId, string serviceName, Guid? excludeServiceId = null)
        {
            return await _context.Services.AnyAsync(s =>
                s.SportCenterId == sportCenterId
                && s.ServiceName == serviceName
                && (!excludeServiceId.HasValue || s.Id != excludeServiceId.Value));
        }

        public async Task<bool> IsUsedByBookingAsync(Guid serviceId)
        {
            return await _context.BookingServices
                .AnyAsync(bs => bs.ServiceId == serviceId);
        }

        public async Task AddAsync(ServiceEntity service)
        {
            await _context.Services.AddAsync(service);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(ServiceEntity service)
        {
            // RULE: A tracked service (from GetByIdAsync) saves its own changes; Update() would also mark its loaded center and links as modified.
            if (_context.Entry(service).State == EntityState.Detached)
                _context.Services.Update(service);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var service = await _context.Services
                .FirstOrDefaultAsync(s => s.Id == id);

            if (service == null)
                return;

            _context.Services.Remove(service);
            await _context.SaveChangesAsync();
        }

        public async Task ReplaceServiceFieldsAsync(Guid serviceId, IEnumerable<Guid> fieldIds)
        {
            var wanted = fieldIds.ToHashSet();
            var current = await _context.FieldServices.Where(fs => fs.ServiceId == serviceId).ToListAsync();

            _context.FieldServices.RemoveRange(current.Where(fs => !wanted.Contains(fs.FieldId)));
            var existing = current.Select(fs => fs.FieldId).ToHashSet();
            await _context.FieldServices.AddRangeAsync(wanted
                .Where(fieldId => !existing.Contains(fieldId))
                .Select(fieldId => new FieldServices { FieldId = fieldId, ServiceId = serviceId }));
            await _context.SaveChangesAsync();
        }

        public async Task ReplaceFieldServicesAsync(Guid fieldId, IEnumerable<Guid> serviceIds)
        {
            var wanted = serviceIds.ToHashSet();
            var current = await _context.FieldServices.Where(fs => fs.FieldId == fieldId).ToListAsync();

            _context.FieldServices.RemoveRange(current.Where(fs => !wanted.Contains(fs.ServiceId)));
            var existing = current.Select(fs => fs.ServiceId).ToHashSet();
            await _context.FieldServices.AddRangeAsync(wanted
                .Where(serviceId => !existing.Contains(serviceId))
                .Select(serviceId => new FieldServices { FieldId = fieldId, ServiceId = serviceId }));
            await _context.SaveChangesAsync();
        }

        private static IQueryable<ServiceEntity> WithDetails(IQueryable<ServiceEntity> query) =>
            query
                .Include(s => s.SportCenter)
                .Include(s => s.FieldServices)
                .AsNoTracking();

        private static void ValidatePagination(ref int pageNumber, ref int pageSize)
        {
            if (pageNumber < 1)
                throw new ArgumentOutOfRangeException(nameof(pageNumber), "Page number must be at least 1.");

            if (pageSize < 1 || pageSize > 100)
                throw new ArgumentOutOfRangeException(nameof(pageSize), "Page size must be between 1 and 100.");
        }
    }
}
