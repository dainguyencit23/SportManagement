
using Microsoft.EntityFrameworkCore;
using SportManagement.Data;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;

namespace SportManagement.Repositories.Implements
{
    public class FavoriteRepository : IFavoriteRepository
    {
        private readonly AppDbContext _context;

        public FavoriteRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<FavoriteListItem>> GetByUserAsync(Guid userId)
        {
            return await _context.FavoriteSportCenters
                .AsNoTracking()
                .Where(f =>
                    f.UserId == userId &&
                    f.SportCenter!.Status == SportCenterStatus.Active)
                .OrderByDescending(f => f.CreatedAt)
                .Select(f => new FavoriteListItem(
                    f,
                    f.SportCenter!,
                    f.SportCenter!.Images.Select(i => i.ImageUrl).FirstOrDefault(),
                    f.SportCenter!.Reviews.Average(r => (double?)r.Rating),
                    f.SportCenter!.Reviews.Count()))
                .ToListAsync();
        }
        public async Task<bool> ExistsAsync(Guid userId, Guid sportCenterId)
        {
            return await _context.FavoriteSportCenters
                .AnyAsync(f =>
                    f.UserId == userId &&
                    f.SportCenterId == sportCenterId);
        }
        public async Task<FavoriteSportCenters?> GetByIdAndUserAsync(
            Guid favoriteId, Guid userId)
        {
            return await _context.FavoriteSportCenters
                .FirstOrDefaultAsync(f =>
                    f.Id == favoriteId &&
                    f.UserId == userId);
        }
        public async Task<bool> CanFavoriteAsync(Guid sportCenterId)
        {
            return await _context.SportCenters
                .AnyAsync(sc =>
                    sc.Id == sportCenterId &&
                    sc.Status == SportCenterStatus.Active);
        }
        public async Task AddAsync(FavoriteSportCenters favorite)
        {
            await _context.FavoriteSportCenters.AddAsync(favorite);
            await _context.SaveChangesAsync();
        }
        public async Task DeleteAsync(Guid favoriteId, Guid userId)
        {
            var favorite = await GetByIdAndUserAsync(favoriteId, userId);

            if (favorite == null)
                return;
            _context.FavoriteSportCenters.Remove(favorite);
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
