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
            var query = _context.FavoriteSportCenters
                .AsNoTracking()
                .Where(f =>
                    f.UserId == userId &&
                    f.SportCenter!.Status == SportCenterStatus.Active)
                .OrderByDescending(f => f.CreatedAt);

            return await ProjectItems(query).ToListAsync();
        }

        public async Task<FavoriteListItem?> GetItemByIdAsync(Guid favoriteId, Guid userId)
        {
            var query = _context.FavoriteSportCenters
                .AsNoTracking()
                .Where(f => f.Id == favoriteId && f.UserId == userId);

            return await ProjectItems(query).FirstOrDefaultAsync();
        }

        public async Task<FavoriteSportCenters?> GetByIdAndUserAsync(Guid favoriteId, Guid userId)
        {
            return await _context.FavoriteSportCenters
                .FirstOrDefaultAsync(f => f.Id == favoriteId && f.UserId == userId);
        }

        public async Task<bool> ExistsAsync(Guid userId, Guid sportCenterId)
        {
            return await _context.FavoriteSportCenters
                .AnyAsync(f => f.UserId == userId && f.SportCenterId == sportCenterId);
        }

        public async Task<SportCenterStatus?> GetSportCenterStatusAsync(Guid sportCenterId)
        {
            return await _context.SportCenters
                .AsNoTracking()
                .Where(sc => sc.Id == sportCenterId)
                .Select(sc => (SportCenterStatus?)sc.Status)
                .FirstOrDefaultAsync();
        }

        public async Task AddAsync(FavoriteSportCenters favorite)
        {
            await _context.FavoriteSportCenters.AddAsync(favorite);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(FavoriteSportCenters favorite)
        {
            _context.FavoriteSportCenters.Remove(favorite);
            await _context.SaveChangesAsync();
        }

        private static IQueryable<FavoriteListItem> ProjectItems(IQueryable<FavoriteSportCenters> query)
        {
            return query.Select(f => new FavoriteListItem(
                f,
                f.SportCenter!,
                f.SportCenter!.Images.Select(i => i.ImageUrl).FirstOrDefault(),
                f.SportCenter!.Reviews.Average(r => (double?)r.Rating),
                f.SportCenter!.Reviews.Count(),
                f.SportCenter!.Fields
                    .Where(x => x.Status == FieldStatus.Active)
                    .Min(x => (decimal?)x.PricePerSlot)));
        }
    }
}
