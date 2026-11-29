using Microsoft.EntityFrameworkCore;
using SportManagement.Data;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
namespace SportManagement.Repositories.Implements
{
    public class UserRepository : IUserRepository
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
                .ThenBy(u => u.Id)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task AddAsync(Users user)
        {
            await _context.Users.AddAsync(user);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Bỏ các entity Added bị lỗi để lần SaveChanges sau không insert lại.
                foreach (var entry in _context.ChangeTracker.Entries()
                             .Where(e => e.State == EntityState.Added)
                             .ToList())
                {
                    entry.State = EntityState.Detached;
                }
                throw;
            }
        }

        public async Task UpdateAsync(Users user)
        {
            if (_context.Entry(user).State == EntityState.Detached)
                _context.Users.Attach(user).State = EntityState.Modified;

            await _context.SaveChangesAsync();
        }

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
                .ThenBy(u => u.Id)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task<bool> EmailExistsAsync(string email, Guid? excludeUserId)
        {
            return await _context.Users.AnyAsync(u =>
                u.Email == email &&
                (excludeUserId == null || u.Id != excludeUserId));
        }

        public async Task<bool> PhoneExistsAsync(string phoneNumber, Guid? excludeUserId)
        {
            return await _context.Users.AnyAsync(u =>
                u.PhoneNumber == phoneNumber &&
                (excludeUserId == null || u.Id != excludeUserId));
        }

        // tìm user theo token mới và cũ => phát hiện token đã bị thay.
        // Không lọc theo Status: AuthService kiểm tra Suspended/Rejected sau bước reuse và hết hạn
        // (đúng thứ tự trong tài liệu);
        public async Task<Users?> GetByRefreshTokenHashAsync(string hash)
        {
            return await _context.Users
                .Include(u => u.UserRoles)
                .ThenInclude(ur => ur.Role)
                .FirstOrDefaultAsync(u =>
                    (u.RefreshTokenHash == hash ||
                     u.PreviousRefreshTokenHash == hash)
                    && u.Status != UserStatus.Deleted);
        }

        // trả true nếu xoay token thành công.
        // đảm bảo chỉ 1 trong 2 request
        public async Task<bool> TryRotateRefreshTokenAsync(Guid userId, string oldHash, string newHash, DateTime expiresAt)
        {
            var affected = await _context.Users
                .Where(u =>
                    u.Id == userId &&
                    u.RefreshTokenHash == oldHash &&
                    (u.Status == UserStatus.Active || u.Status == UserStatus.Pending))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(u => u.PreviousRefreshTokenHash, oldHash)
                    .SetProperty(u => u.RefreshTokenHash, newHash)
                    .SetProperty(u => u.RefreshTokenExpiresAt, expiresAt));

            return affected == 1;
        }

        // Xóa refresh token (reuse bị phát hiện, đổi/reset mật khẩu...)
        public async Task RevokeRefreshTokensAsync(Guid userId)
        {
            await _context.Users
                .Where(u => u.Id == userId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(u => u.RefreshTokenHash, (string?)null)
                    .SetProperty(u => u.PreviousRefreshTokenHash, (string?)null)
                    .SetProperty(u => u.RefreshTokenExpiresAt, (DateTime?)null));
        }

        // logout (không tìm thấy cũng không lỗi)
        public async Task RevokeByTokenHashAsync(string hash)
        {
            await _context.Users
                .Where(u => u.RefreshTokenHash == hash || u.PreviousRefreshTokenHash == hash)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(u => u.RefreshTokenHash, (string?)null)
                    .SetProperty(u => u.PreviousRefreshTokenHash, (string?)null)
                    .SetProperty(u => u.RefreshTokenExpiresAt, (DateTime?)null));
        }

        // forgot password


        // Đặt trước một lượt nhập mã (atomic). Trả true nếu còn lượt và đã tính lượt này.
        // Gọi TRƯỚC khi so mã để request song song không vượt quá maxAttempts.
        public async Task<bool> TryReserveResetAttemptAsync(Guid userId, int maxAttempts)
        {
            var affected = await _context.Users
                .Where(u => u.Id == userId
                            && (u.Status == UserStatus.Active || u.Status == UserStatus.Pending)
                            && u.ResetCodeHash != null
                            && u.ResetCodeAttempts < maxAttempts)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(u => u.ResetCodeAttempts, u => u.ResetCodeAttempts + 1));

            return affected == 1;
        }

        // Lượt hiện tại đã được tính ở TryReserveResetAttemptAsync nên dùng <= maxAttempts.
        public async Task<bool> TryConsumeResetCodeAsync(Guid userId, string codeHash, DateTime nowUtc, int maxAttempts)
        {
            var affected = await _context.Users
                .Where(u => u.Id == userId
                            && (u.Status == UserStatus.Active || u.Status == UserStatus.Pending)
                            && u.ResetCodeHash == codeHash
                            && u.ResetCodeExpiresAt > nowUtc
                            && u.ResetCodeAttempts <= maxAttempts)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(u => u.ResetCodeHash, (string?)null)
                    .SetProperty(u => u.ResetCodeExpiresAt, (DateTime?)null)
                    .SetProperty(u => u.ResetCodeAttempts, 0));

            return affected == 1;
        }
        // Chỉ ghi mã mới nếu chưa có mã, hoặc mã cũ đã qua thời gian cooldown.
        // Một câu UPDATE có điều kiện nên request song song chỉ có 1 request thắng.
        public async Task<bool> TrySetResetCodeAsync(Guid userId, string codeHash, DateTime expiresAt, DateTime cooldownThreshold, int maxAttempts)
        {
            var affected = await _context.Users
                .Where(u => u.Id == userId
                            && (u.Status == UserStatus.Active || u.Status == UserStatus.Pending)
                            && (u.ResetCodeHash == null
                                || u.ResetCodeExpiresAt == null
                                || u.ResetCodeExpiresAt <= cooldownThreshold
                                || u.ResetCodeAttempts >= maxAttempts))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(u => u.ResetCodeHash, codeHash)
                    .SetProperty(u => u.ResetCodeExpiresAt, expiresAt)
                    .SetProperty(u => u.ResetCodeAttempts, 0));

            return affected == 1;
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