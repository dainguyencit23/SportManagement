using SportManagement.DTOs.Page;
using SportManagement.DTOs.Users;
using SportManagement.Models;

namespace SportManagement.Services.Interfaces
{
    public interface IUserService
    {
        Task<UserResponseDto?> GetByIdAsync(Guid userId);
        Task<PagedResultDto<UserResponseDto>> GetAllAsync(PaginationParams parameters);
        Task<PagedResultDto<UserResponseDto>> SearchAsync(string? keyword, UserStatus? status, string? roleName, PaginationParams parameters);
        Task<UserResponseDto> UpdateProfileAsync(Guid userId, UpdateUserDto request);
        Task<UserResponseDto> UpdateAvatarAsync(Guid userId, IFormFile file);
        Task<UserResponseDto> RemoveAvatarAsync(Guid userId);
        Task SetStatusAsync(Guid adminId, Guid userId, UserStatus status, string? reason = null);
        Task DeleteAsync(Guid adminId, Guid userId);

        Task<bool> IsEmailAvailableAsync(string email, Guid? excludeUserId = null);
        Task<bool> IsPhoneAvailableAsync(string phone, Guid? excludeUserId = null);
    }
}
