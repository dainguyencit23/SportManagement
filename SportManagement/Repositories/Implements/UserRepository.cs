using Microsoft.EntityFrameworkCore;
using SportManagement.Data;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
namespace SportManagement.Repositories.Implements
{
    public class UserRepository : IUserRepository //nhớ khai báo interfaces trong Program.cs
    {
        private readonly AppDbContext _context;

        public UserRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<Users?> GetByIdAsync(Guid id)
        {
            return await _context.Users
                .Include(u => u.UserRoles)
                .ThenInclude(ur => ur.Role)
                .FirstOrDefaultAsync(u => u.Id == id && u.Status != UserStatus.Deleted);
        }

        public async Task<Users?> GetByEmailAsync(string email)
        {
            return await _context.Users
                .Include(u => u.UserRoles)
                .ThenInclude(ur => ur.Role)
                .FirstOrDefaultAsync(u => u.Email == email && u.Status != UserStatus.Deleted);
        }

        public async Task<(IEnumerable<Users> Items, int TotalCount)> GetAllAsync(int pageNumber, int pageSize)
        {
            ValidatePagination(ref pageNumber, ref pageSize);

            var query = _context.Users
                .Where(u => u.Status != UserStatus.Deleted)
                .Include(u => u.UserRoles)
                    .ThenInclude(ur => ur.Role)
                .AsNoTracking();

            var totalCount = await query.CountAsync();
            var items = await query
                .OrderByDescending(u => u.CreatedAt)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task AddAsync(Users user)
        {
            await _context.Users.AddAsync(user);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(Users user)
        {
            _context.Users.Update(user);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var user = await GetByIdAsync(id);
            if (user == null)
                return;
            user.Status = UserStatus.Deleted;
            await _context.SaveChangesAsync();
        }

        // admin manage user
        public async Task<(IEnumerable<Users> Items, int TotalCount)> SearchAsync(string? keyword, UserStatus? status, string? roleName, int pageNumber, int pageSize)
        {
            ValidatePagination(ref pageNumber, ref pageSize);

            var query = _context.Users
                 .Include(u => u.UserRoles)
                 .ThenInclude(ur => ur.Role)
                 .Where(u => u.Status != UserStatus.Deleted)
                 .AsNoTracking();
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var k = keyword.Trim();

                query = query.Where(u =>
                    (u.Name != null && u.Name.Contains(k)) ||
                    (u.Email != null && u.Email.Contains(k)) ||
                    (u.PhoneNumber != null && u.PhoneNumber.Contains(k)));
            }
            if (status.HasValue)
                query = query.Where(u => u.Status == status.Value);
            if (!string.IsNullOrWhiteSpace(roleName))
            {
                query = query.Where(u => u.UserRoles.Any(ur => ur.Role != null && ur.Role.RoleName == roleName));
            }

            // dùng để in list
            var totalCount = await query.CountAsync();
            var items = await query
                .OrderByDescending(u => u.CreatedAt)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);


        }

        // kiểm tra khi đăng ký tài khoản
        public async Task<bool> EmailExistsAsync(string email, Guid? excludeUserId)
        {
            return await _context.Users.AnyAsync(u => u.Email == email && u.Status != UserStatus.Deleted && (excludeUserId == null || u.Id != excludeUserId));
        }
        public async Task<bool> PhoneExistsAsync(string phoneNumber, Guid? excludeUserId)
        {
            return await _context.Users.AnyAsync(u => u.PhoneNumber == phoneNumber && u.Status != UserStatus.Deleted && (excludeUserId == null || u.Id != excludeUserId)); // trong trường hợp chủ phone đổi name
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
