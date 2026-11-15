using Microsoft.EntityFrameworkCore;
using SportManagement.Data;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;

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

        public async Task<(IEnumerable<Fields> Items, int TotalCount)> GetActiveBySportCenterIdAsync(Guid sportCenterId, int pageNumber, int pageSize)
        {
            ValidatePagination(pageNumber, pageSize);

            var query = _context.Fields
                .Where(f => f.SportCenterId == sportCenterId && f.Status == FieldStatus.Active)
                .AsNoTracking();

            var totalCount = await query.CountAsync();
            var items = await query
                .OrderBy(f => f.FieldName)
                .ThenBy(f => f.Id)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task<(IEnumerable<Fields> Items, int TotalCount)> GetActiveAsync(int pageNumber, int pageSize)
        {
            ValidatePagination(pageNumber, pageSize);

            var query = _context.Fields
                .Where(f => f.Status == FieldStatus.Active)
                .Include(f => f.SportCenter)
                .AsNoTracking();

            var totalCount = await query.CountAsync();
            var items = await query
                .OrderBy(f => f.FieldName)
                .ThenBy(f => f.Id)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task AddAsync(Fields field)
        {
            await _context.Fields.AddAsync(field);
            await _context.SaveChangesAsync();
        }

        private static void ValidatePagination(int pageNumber, int pageSize)
        {
            if (pageNumber < 1)
                throw new ArgumentOutOfRangeException(nameof(pageNumber), "Page number must be at least 1.");

            if (pageSize < 1)
                throw new ArgumentOutOfRangeException(nameof(pageSize), "Page size must be greater than 0.");
        }

        public async Task UpdateAsync(Fields field)
        {
            _context.Fields.Update(field);
            await _context.SaveChangesAsync();
        }
    }
}
