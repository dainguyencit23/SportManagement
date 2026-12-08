using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SportManagement.DTOs.Page;
using SportManagement.DTOs.Users;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;
namespace SportManagement.Services.Implements
{
    public class UserService : IUserService
    {
        private const string PlayerRole = "Player";
        private const string OwnerRole = "Owner";
        private const string AdminRole = "Admin";
        private const int MaxNameLength = 255;
        private const int MaxEmailLength = 255;
        private const int MaxAvatarUrlLength = 2048;
        private const int MaxKeywordLength = 255;
        private readonly IUserRepository _userRepo;
        private readonly INotificationService _notificationService;
        private readonly IBookingRepository _bookingRepo;
        private readonly IFileStorage _fileStorage;
        private readonly ILogger<UserService> _logger;
        private readonly IEmailSender _emailSender;

        public UserService(IUserRepository userRepo, INotificationService notificationService, IBookingRepository bookingRepo, IFileStorage fileStorage, ILogger<UserService> logger, IEmailSender emailSender)
        {
            _userRepo = userRepo;
            _notificationService = notificationService;
            _bookingRepo = bookingRepo;
            _fileStorage = fileStorage;
            _logger = logger;
            _emailSender = emailSender;
        }

        public async Task<UserResponseDto> UpdateAvatarAsync(Guid userId, IFormFile file)
        {
            var user = await _userRepo.GetByIdAsync(userId) ?? throw new KeyNotFoundException("User not found");
            var validated = await ImageFileRules.ValidateAsync(file);
            string newUrl;
            await using (validated.Content)
                newUrl = await _fileStorage.SaveAsync(validated.Content, "avatars", validated.Extension);
            var oldUrl = user.AvatarUrl;
            user.AvatarUrl = newUrl;
            user.UpdatedAt = DateTime.UtcNow;
            try
            {
                await _userRepo.UpdateAsync(user);
            }
            catch
            {
                await _fileStorage.DeleteAsync(newUrl);
                throw;
            }
            await _fileStorage.DeleteAsync(oldUrl);
            return MapToDto(user);
        }

        public async Task<UserResponseDto> RemoveAvatarAsync(Guid userId)
        {
            var user = await _userRepo.GetByIdAsync(userId) ?? throw new KeyNotFoundException("User not found");
            var oldUrl = user.AvatarUrl;
            if (oldUrl == null)
                return MapToDto(user);
            user.AvatarUrl = null;
            user.UpdatedAt = DateTime.UtcNow;
            await _userRepo.UpdateAsync(user);
            await _fileStorage.DeleteAsync(oldUrl);
            return MapToDto(user);
        }

        public async Task<UserResponseDto?> GetByIdAsync(Guid userId)
        {
            var user = await _userRepo.GetByIdAsync(userId);
            return user == null ? null : MapToDto(user);
        }

        public async Task<PagedResultDto<UserResponseDto>> GetAllAsync(PaginationParams parameters)
        {
            ArgumentNullException.ThrowIfNull(parameters);
            var (items, totalCount) = await _userRepo.GetAllAsync(parameters.PageNumber, parameters.PageSize);
            return BuildPage(items, totalCount, parameters);
        }

        public async Task<PagedResultDto<UserResponseDto>> SearchAsync(string? keyword, UserStatus? status, string? roleName, PaginationParams parameters)
        {
            ArgumentNullException.ThrowIfNull(parameters);
            var key = string.IsNullOrWhiteSpace(keyword) ? null : keyword.Trim();
            if (key != null && key.Length > MaxKeywordLength)
                throw new ArgumentException($"Keyword must not exceed {MaxKeywordLength} characters");

            if (status.HasValue && !Enum.IsDefined(status.Value))
                throw new ArgumentException("Invalid status filter");
            var role = string.IsNullOrWhiteSpace(roleName) ? null : CanonicalRole(roleName);
            var (items, totalCount) = await _userRepo.SearchAsync(key, status, role, parameters.PageNumber, parameters.PageSize);
            return BuildPage(items, totalCount, parameters);
        }

        public async Task<UserResponseDto> UpdateProfileAsync(Guid userId, UpdateUserDto request)
        {
            ArgumentNullException.ThrowIfNull(request);
            var user = await _userRepo.GetByIdAsync(userId) ?? throw new KeyNotFoundException("User not found");
            var name = NormalizeText(request.Name);
            if (name.Length == 0)
                throw new ArgumentException("Name is required");
            if (name.Length > MaxNameLength)
                throw new ArgumentException($"Name must not exceed {MaxNameLength} characters");
            string? newPhone = user.PhoneNumber;
            if (request.PhoneNumber != null)
            {
                var phone = request.PhoneNumber.Trim();
                if (phone.Length == 0)
                {
                    newPhone = null;
                }
                else
                {
                    PhoneRules.Validate(phone);
                    phone = PhoneRules.Normalize(phone);
                    if (!string.Equals(phone, user.PhoneNumber, StringComparison.Ordinal) && await _userRepo.PhoneExistsAsync(phone, userId))
                        throw new InvalidOperationException("Phone number is already registered");
                    newPhone = phone;
                }
            }
            string? newAvatar = user.AvatarUrl;
            if (request.AvatarUrl != null)
            {
                var avatar = request.AvatarUrl.Trim();
                if (avatar.Length > MaxAvatarUrlLength)
                    throw new ArgumentException($"Avatar URL must not exceed {MaxAvatarUrlLength} characters");
                newAvatar = avatar.Length == 0 ? null : avatar;
            }
            var oldAvatar = user.AvatarUrl;
            user.Name = name;
            user.PhoneNumber = newPhone;
            user.AvatarUrl = newAvatar;
            user.UpdatedAt = DateTime.UtcNow;
            try
            {
                await _userRepo.UpdateAsync(user);
            }
            catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
            {
                throw new InvalidOperationException("Phone number is already registered");
            }

            if (!string.Equals(oldAvatar, newAvatar, StringComparison.Ordinal))
                await _fileStorage.DeleteAsync(oldAvatar);
            return MapToDto(user);
        }

        public async Task SetStatusAsync(Guid adminId, Guid userId, UserStatus status, string? reason = null)
        {
            await RoleGuard.RequireActiveAsync(_userRepo, adminId, AdminRole, "Only an active administrator can manage users");
            var user = await _userRepo.GetByIdAsync(userId) ?? throw new KeyNotFoundException("User not found");
            var current = user.Status;
            if (current == UserStatus.Active && status == UserStatus.Suspended)
            {
                if (HasRole(user, AdminRole))
                    throw new InvalidOperationException("Admin accounts cannot be locked");
                user.Status = UserStatus.Suspended;
                ClearRefreshToken(user);
                if (!string.IsNullOrWhiteSpace(reason))
                    _logger.LogInformation("User {UserId} locked. Reason: {Reason}", userId, reason.Trim());
            }
            else if (current == UserStatus.Suspended && status == UserStatus.Active)
            {
                user.Status = UserStatus.Active;
            }
            else if (current == UserStatus.Pending &&
                     (status == UserStatus.Active || status == UserStatus.Rejected))
            {
                if (!HasRole(user, OwnerRole))
                    throw new InvalidOperationException("Only owner accounts can be approved or rejected");
                user.Status = status;
            }
            else
            {
                throw new InvalidOperationException($"The account status cannot be changed from {current} to {status}");
            }
            user.UpdatedAt = DateTime.UtcNow;
            await _userRepo.UpdateAsync(user);
            if (current == UserStatus.Pending)
                await TryNotifyOwnerDecisionAsync(user.Id, user.Email, status == UserStatus.Active, reason);
        }

        public async Task DeleteAsync(Guid adminId, Guid userId)
        {
            await RoleGuard.RequireActiveAsync(_userRepo, adminId, AdminRole, "Only an active administrator can manage users");
            var user = await _userRepo.GetByIdAsync(userId) ?? throw new KeyNotFoundException("User not found");
            if (HasRole(user, AdminRole))
                throw new InvalidOperationException("Admin accounts cannot be deleted");
            if (HasRole(user, OwnerRole))
                throw new InvalidOperationException("Owner accounts cannot be deleted. Lock the account instead");
            if (await _bookingRepo.HasUpcomingConfirmedBookingsByUserAsync(userId, DateTime.Now))
                throw new InvalidOperationException("User has upcoming confirmed bookings and cannot be deleted");
            if (await _bookingRepo.HasUnfinishedActivityByUserAsync(userId))
                throw new InvalidOperationException("User has pending bookings, payments or recoveries and cannot be deleted");
            user.Status = UserStatus.Deleted;
            ClearRefreshToken(user);
            user.ResetCodeHash = null;
            user.ResetCodeExpiresAt = null;
            user.ResetCodeAttempts = 0;
            var oldAvatar = user.AvatarUrl;
            user.Email = $"deleted_{user.Id:N}@deleted.invalid";
            user.PhoneNumber = null;
            user.AvatarUrl = null;
            user.UpdatedAt = DateTime.UtcNow;
            await _userRepo.UpdateAsync(user);
            await _fileStorage.DeleteAsync(oldAvatar);
        }

        public async Task<bool> IsEmailAvailableAsync(string email, Guid? excludeUserId = null)
        {
            var value = email?.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(value))
                throw new ArgumentException("Email is required");
            if (value.Length > MaxEmailLength || !new EmailAddressAttribute().IsValid(value))
                throw new ArgumentException("Email is not valid");
            return !await _userRepo.EmailExistsAsync(value, excludeUserId);
        }

        public async Task<bool> IsPhoneAvailableAsync(string phone, Guid? excludeUserId = null)
        {
            var value = phone?.Trim();
            if (string.IsNullOrEmpty(value))
                return true;
            if (!PhoneRules.IsValid(value))
                return false;
            return !await _userRepo.PhoneExistsAsync(PhoneRules.Normalize(value), excludeUserId);
        }

        private async Task TryNotifyOwnerDecisionAsync(Guid userId, string email, bool approved, string? reason)
        {
            var reasonText = string.IsNullOrWhiteSpace(reason) ? "No reason was provided" : reason.Trim();
            try
            {
                if (approved)
                    await _notificationService.NotifyOwnerApprovedAsync(userId);
                else
                    await _notificationService.NotifyOwnerRejectedAsync(userId, reasonText);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Owner decision notification failed for user {UserId}", userId);
            }

            try
            {
                if (approved)
                    await _emailSender.SendAsync(email, "Your owner account has been approved", "Your owner account has been approved. You can now sign in and manage your sport centers");
                else
                    await _emailSender.SendAsync(email, "Your owner account has been rejected", $"Your owner account registration has been rejected. Reason: {reasonText}");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Owner decision email failed for user {UserId}", userId);
            }
        }

        private static void ClearRefreshToken(Users user)
        {
            user.RefreshTokenHash = null;
            user.PreviousRefreshTokenHash = null;
            user.RefreshTokenExpiresAt = null;
        }

        private static bool HasRole(Users user, string roleName)
        {
            return user.UserRoles.Any(ur => ur.Role != null && string.Equals(ur.Role.RoleName, roleName, StringComparison.OrdinalIgnoreCase));
        }

        private static string CanonicalRole(string roleName)
        {
            var value = roleName.Trim();
            if (value.Equals(PlayerRole, StringComparison.OrdinalIgnoreCase)) return PlayerRole;
            if (value.Equals(OwnerRole, StringComparison.OrdinalIgnoreCase)) return OwnerRole;
            if (value.Equals(AdminRole, StringComparison.OrdinalIgnoreCase)) return AdminRole;
            throw new ArgumentException("Invalid role filter. Choose Player, Owner or Admin");
        }

        private static string NormalizeText(string? input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;
            return string.Join(' ', input.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        }

        private static PagedResultDto<UserResponseDto> BuildPage(IEnumerable<Users> items, int totalCount, PaginationParams parameters)
        {
            return new PagedResultDto<UserResponseDto>(items.Select(MapToDto).ToList(), totalCount, parameters.PageNumber, parameters.PageSize);
        }

        private static UserResponseDto MapToDto(Users user)
        {
            return new UserResponseDto
            {
                Id = user.Id,
                Name = user.Name ?? string.Empty,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                AvatarUrl = user.AvatarUrl,
                Status = user.Status?.ToString() ?? string.Empty,
                Roles = user.UserRoles
                    .Where(ur => ur.Role != null)
                    .Select(ur => ur.Role!.RoleName)
                    .ToList(),
                CreatedAt = user.CreatedAt,
                UpdatedAt = user.UpdatedAt
            };
        }
    }
}