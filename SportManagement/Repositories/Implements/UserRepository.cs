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
                .FirstOrDefaultAsync(u => u.Id == id  && u.Status != UserStatus.Deleted);
        }

        public async Task<Users?> GetByEmailAsync(string email)
        {
            return await _context.Users
                .Include(u => u.UserRoles)
                .ThenInclude(ur => ur.Role)
                .FirstOrDefaultAsync(u => u.Email == email && u.Status != UserStatus.Deleted);
        }

        public async Task<IEnumerable<Users>> GetAllAsync()
        {
            return await _context.Users
                .Include(u => u.UserRoles)
                .ThenInclude(ur => ur.Role)
                .Where(u => u.Status != UserStatus.Deleted)
                .AsNoTracking()
                .ToListAsync();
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
    }
}
