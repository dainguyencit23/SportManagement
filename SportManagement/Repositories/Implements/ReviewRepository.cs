using Microsoft.EntityFrameworkCore;
using SportManagement.Data;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;

namespace SportManagement.Repositories.Implements
{
    public class ReviewRepository : IReviewRepository
    {
        private readonly AppDbContext _context;

        public ReviewRepository(AppDbContext context)
        {
            _context = context;
        }
        public async Task<Reviews?> GetByIdAsync(Guid id)
        {
            return await _context.Reviews
                .Include(r => r.User)
                .FirstOrDefaultAsync(r => r.Id == id);
        }

        public async Task<Reviews?> GetByIdAndUserAsync(Guid reviewId, Guid userId)
        {
            return await _context.Reviews
                .Include(r => r.User)
                .FirstOrDefaultAsync(r => r.Id == reviewId && r.UserId == userId);
        }
        public async Task<Reviews?> GetByIdAndOwnerAsync(Guid reviewId, Guid ownerId)
        {
            return await _context.Reviews
                .Include(r => r.SportCenter)
                .FirstOrDefaultAsync(r =>
                    r.Id == reviewId &&
                    r.SportCenter!.OwnerId == ownerId);
        }

        public async Task<bool> ExistsForBookingAsync(Guid bookingId)
        {
            return await _context.Reviews.AnyAsync(r => r.BookingId == bookingId);
        }

        public async Task<(IEnumerable<Reviews> Items, int TotalCount)> GetByUserAsync(Guid userId, int pageNumber, int pageSize)
        {
            ValidatePagination(ref pageNumber, ref pageSize);

            var query = _context.Reviews
                .Include(r => r.User)
                .AsNoTracking()
                .Where(r => r.UserId == userId);

            var totalCount = await query.CountAsync();
            var items = await query
                .OrderByDescending(r => r.CreatedAt)
                .ThenBy(r => r.Id)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task<(IEnumerable<Reviews> Items, int TotalCount)> SearchAsync(
            Guid? sportCenterId, int? rating, string? keyword, int pageNumber, int pageSize)
        {
            ValidatePagination(ref pageNumber, ref pageSize);

            IQueryable<Reviews> query = _context.Reviews
                .Include(r => r.User)
                .AsNoTracking();

            if (sportCenterId.HasValue)
                query = query.Where(r => r.SportCenterId == sportCenterId.Value);

            if (rating.HasValue)
                query = query.Where(r => r.Rating == rating.Value);

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var k = keyword.Trim();
                query = query.Where(r =>
                    (r.Comment != null && r.Comment.Contains(k)) ||
                    (r.User != null && r.User.Name != null && r.User.Name.Contains(k)));
            }

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderByDescending(r => r.CreatedAt)
                .ThenBy(r => r.Id)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task<(List<Reviews> Items, int TotalCount)> GetBySportCenterAsync(Guid sportCenterId, int pageNumber, int pageSize)
        {
            ValidatePagination(ref pageNumber, ref pageSize);

            var query = _context.Reviews
                .Include(r => r.User)
                .AsNoTracking()
                .Where(r => r.SportCenterId == sportCenterId);

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderByDescending(r => r.CreatedAt)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task<(IEnumerable<Reviews> Items, int TotalCount)> GetByOwnerAsync(Guid ownerId, int pageNumber, int pageSize)
        {
            ValidatePagination(ref pageNumber, ref pageSize);

            var query = _context.Reviews
                .Include(r => r.User)
                .Include(r => r.SportCenter)
                .AsNoTracking()
                .Where(r => r.SportCenter!.OwnerId == ownerId);

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderByDescending(r => r.CreatedAt)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task<(List<Reviews> Items, int TotalCount)> GetAllForAdminAsync(int pageNumber, int pageSize)
        {
            ValidatePagination(ref pageNumber, ref pageSize);

            var query = _context.Reviews
                .Include(r => r.User)
                .Include(r => r.SportCenter)
                .AsNoTracking();

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderByDescending(r => r.CreatedAt)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task<RatingSummary> GetRatingSummaryAsync(Guid sportCenterId)
        {
            var summary = await _context.Reviews
                .AsNoTracking()
                .Where(r => r.SportCenterId == sportCenterId)
                .GroupBy(r => r.SportCenterId)
                .Select(g => new
                {
                    Count = g.Count(),
                    Average = g.Average(r => (double?)r.Rating)
                })
                .FirstOrDefaultAsync();

            return new RatingSummary(
                summary?.Average,
                summary?.Count ?? 0
            );
        }

        public async Task AddAsync(Reviews review)
        {
            await _context.Reviews.AddAsync(review);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(Reviews review)
        {
            _context.Reviews.Update(review);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var review = await GetByIdAsync(id);
            if (review == null)
                return;
            _context.Reviews.Remove(review);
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