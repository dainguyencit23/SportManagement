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

        public async Task<(IEnumerable<ServiceEntity> Items, int TotalCount)> GetActiveAsync(int pageNumber, int pageSize)
        {
            ValidatePagination(ref pageNumber, ref pageSize);

            var query = _context.Services
                .Where(s => s.Status == ServiceStatus.Active)
                .AsNoTracking();

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderBy(s => s.ServiceName)
                .ThenBy(s => s.Id)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task<IEnumerable<ServiceEntity>> GetListAsync(ServiceStatus? status = null, string? keyword = null)
        {
            var query = _context.Services.AsNoTracking();

            if (status.HasValue)
                query = query.Where(s => s.Status == status.Value);

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                query = query.Where(s => s.ServiceName.Contains(keyword.Trim()));
            }

            return await query
                .OrderBy(s => s.ServiceName)
                .ThenBy(s => s.Id)
                .ToListAsync();
        }

        public async Task<bool> NameExistsAsync(
            string serviceName,
            Guid? excludeServiceId = null)
        {
            return await _context.Services.AnyAsync(s => s.ServiceName == serviceName && (!excludeServiceId.HasValue || s.Id != excludeServiceId.Value));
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

        private static void ValidatePagination(ref int pageNumber, ref int pageSize)
        {
            if (pageNumber < 1)
                throw new ArgumentOutOfRangeException(nameof(pageNumber), "Page number must be at least 1.");

            if (pageSize < 1 || pageSize > 100)
                throw new ArgumentOutOfRangeException(nameof(pageSize), "Page size must be between 1 and 100.");
        }
    }
}