using SportManagement.Models;

namespace SportManagement.Repositories.Interfaces
{
    public interface IUserRepository
    {
        Task<Users?> GetByIdAsync(Guid id);
        Task<Users?> GetByEmailAsync(string email);
        Task<(IEnumerable<Users> Items, int TotalCount)> GetAllAsync(int pageNumber, int pageSize);
        Task<(IEnumerable<Users> Items, int TotalCount)> SearchAsync(string? keyword, UserStatus? status, string? roleName, int pageNumber, int pageSize);

        Task<bool> EmailExistsAsync(string email, Guid? excludeUserId);
        Task<bool> PhoneExistsAsync(string phoneNumber, Guid? excludeUserId);

        Task AddAsync(Users user);
        Task UpdateAsync(Users user);

        Task<Users?> GetByRefreshTokenHashAsync(string hash);
        Task<bool> TryRotateRefreshTokenAsync(Guid userId, string oldHash, string newHash, DateTime expiresAt);
        Task RevokeRefreshTokensAsync(Guid userId);
        Task RevokeByTokenHashAsync(string hash);

        Task<bool> TryReserveResetAttemptAsync(Guid userId, int maxAttempts);
        Task<bool> TryConsumeResetCodeAsync(Guid userId, string codeHash, DateTime nowUtc, int maxAttempts);
        Task<bool> TrySetResetCodeAsync(Guid userId, string codeHash, DateTime expiresAt, DateTime cooldownThreshold, int maxAttempts);
    }
}