using SportManagement.Models;

namespace SportManagement.Repositories.Interfaces
{
    public interface IUserRepository
    {
        Task<Users?> GetByIdAsync(Guid id);
        Task<Users?> GetByEmailAsync(string email);

        Task<(IEnumerable<Users> Items, int TotalCount)> GetAllAsync(int pageNumber, int pageSize);
        Task AddAsync(Users user);
        Task UpdateAsync(Users user);
        Task DeleteAsync(Guid id);

        // admin manage user
        Task<(IEnumerable<Users> Items, int TotalCount)> SearchAsync(string? keyword, UserStatus? status, string? roleName, int pageNumber, int pageSize);

        // kiểm tra khi đăng ký tài khoản
        Task<bool> EmailExistsAsync(string email, Guid? excludeUserId);
        Task<bool> PhoneExistsAsync(string phoneNumber, Guid? excludeUserId);

        Task<Users?> GetByRefreshTokenHashAsync(string hash);   // khớp hash hiện tại HOẶC hash cũ
        Task<bool> TryRotateRefreshTokenAsync(Guid userId, string oldHash, string newHash, DateTime expiresAt);
        Task RevokeRefreshTokensAsync(Guid userId);
        Task RevokeByTokenHashAsync(string hash);
    }
}
