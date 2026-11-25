using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using SportManagement.DTOs.Authentication;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;
using System.ComponentModel.DataAnnotations;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace SportManagement.Services.Implements
{
    public class AuthService : IAuthService
    {
        private const string PlayerRole = "Player";
        private const string OwnerRole = "Owner";
        private const string AdminRole = "Admin";

        private const int RefreshTokenDays = 7;
        private const int DefaultAccessTokenMinutes = 15;
        private const int ResetCodeMinutes = 10;
        private const int ResetCodeMaxAttempts = 5;
        private const int ResetTokenMinutes = 10;
        private const int ResetCodeCooldownSeconds = 60;
        private const string ResetPurpose = "password_reset";

        private const string InvalidPasscodeMessage = "The passcode is incorrect or has expired.";
        private const string ResetSessionExpiredMessage = "The reset session has expired. Please request a new passcode.";

        private readonly IUserRepository _userRepo;
        private readonly IRoleRepository _roleRepo;
        private readonly INotificationService _notificationService;
        private readonly IEmailSender _emailSender;
        private readonly IGoogleTokenValidator _googleValidator;
        private readonly IConfiguration _config;
        private readonly ILogger<AuthService> _logger;
        private readonly PasswordHasher<Users> _hasher = new();

        public AuthService(
            IUserRepository userRepo,
            IRoleRepository roleRepo,
            INotificationService notificationService,
            IEmailSender emailSender,
            IGoogleTokenValidator googleValidator,
            IConfiguration config,
            ILogger<AuthService> logger)
        {
            _userRepo = userRepo;
            _roleRepo = roleRepo;
            _notificationService = notificationService;
            _emailSender = emailSender;
            _googleValidator = googleValidator;
            _config = config;
            _logger = logger;
        }

        public async Task<RegisterResponseDto> RegisterAsync(RegisterRequestDto request)
        {
            ArgumentNullException.ThrowIfNull(request);

            var roleName = ResolveRoleName(request.Role);

            var email = request.Email?.Trim().ToLowerInvariant() ?? string.Empty;
            if (!IsValidEmail(email))
                throw new ArgumentException("Invalid email format.");

            var name = NormalizeText(request.Name);
            if (name.Length > 255)
                throw new ArgumentException("Name must not exceed 255 characters.");

            var phone = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim();
            if (phone != null)
            {
                PhoneRules.Validate(phone);
                phone = PhoneRules.Normalize(phone);
            }
            if (request.Password != request.ConfirmPassword)
                throw new ArgumentException("Password and confirm password do not match.");

            PasswordPolicy.Validate(request.Password);

            if (await _userRepo.EmailExistsAsync(email, null))
                throw new InvalidOperationException("Email is already registered.");

            if (phone != null && await _userRepo.PhoneExistsAsync(phone, null))
                throw new InvalidOperationException("Phone number is already registered.");

            var role = await _roleRepo.GetByNameAsync(roleName)
                       ?? throw new InvalidOperationException($"Role '{roleName}' is not configured.");

            var user = new Users
            {
                Name = name.Length == 0 ? null : name,
                Email = email,
                PhoneNumber = phone,
                Status = roleName == OwnerRole ? UserStatus.Pending : UserStatus.Active
            };
            user.PasswordHash = _hasher.HashPassword(user, request.Password);
            user.UserRoles.Add(new UserRoles { UserId = user.Id, RoleId = role.Id });

            try
            {
                await _userRepo.AddAsync(user);
            }
            catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
            {
                throw new InvalidOperationException("Email or phone number is already registered.");
            }

            await TryNotifyRegistrationAsync(user.Id);

            return new RegisterResponseDto
            {
                UserId = user.Id,
                Name = user.Name ?? string.Empty,
                Email = user.Email,
                Roles = new List<string> { roleName },
                Status = user.Status.ToString()
            };
        }

        public async Task<LoginResponseDto> LoginAsync(LoginRequestDto request)
        {
            ArgumentNullException.ThrowIfNull(request);

            var email = request.Email?.Trim().ToLowerInvariant() ?? string.Empty;
            var user = await _userRepo.GetByEmailAsync(email);

            if (user == null || !VerifyPassword(user, user.PasswordHash, request.Password))
                throw new UnauthorizedAccessException("Incorrect email or password.");

            EnsureAccountAllowed(user);

            return await IssueTokensAsync(user);
        }

        public async Task<LoginResponseDto> LoginWithGoogleAsync(string idToken)
        {
            var info = await _googleValidator.ValidateAsync(idToken);

            if (!info.EmailVerified || string.IsNullOrWhiteSpace(info.Email))
                throw new UnauthorizedAccessException("Your Google email is not verified.");

            var email = info.Email.Trim().ToLowerInvariant();
            var user = await _userRepo.GetByEmailAsync(email);

            if (user == null)
            {
                user = await CreatePlayerFromGoogleAsync(email, info);
            }
            else
            {
                EnsureAccountAllowed(user);

                if (string.IsNullOrWhiteSpace(user.Name) && !string.IsNullOrWhiteSpace(info.Name))
                    user.Name = Truncate(NormalizeText(info.Name), 255);
                if (string.IsNullOrWhiteSpace(user.AvatarUrl) && !string.IsNullOrWhiteSpace(info.Picture))
                    user.AvatarUrl = info.Picture;
            }

            return await IssueTokensAsync(user);
        }

        public Task<bool> ValidateTokenAsync(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
                return Task.FromResult(false);

            try
            {
                new JwtSecurityTokenHandler().ValidateToken(token, GetValidationParameters(AccessAudience), out _);
                return Task.FromResult(true);
            }
            catch (Exception)
            {
                return Task.FromResult(false);
            }
        }

        public async Task<LoginResponseDto> RefreshTokenAsync(string refreshToken)
        {
            if (string.IsNullOrWhiteSpace(refreshToken))
                throw new UnauthorizedAccessException("Invalid refresh token.");

            var oldHash = HashToken(refreshToken);
            var user = await _userRepo.GetByRefreshTokenHashAsync(oldHash);
            if (user == null)
                throw new UnauthorizedAccessException("Invalid refresh token.");

            if (user.RefreshTokenHash != oldHash)
            {
                await _userRepo.RevokeRefreshTokensAsync(user.Id);
                throw new UnauthorizedAccessException("Refresh token has already been used. Please log in again.");
            }

            if (user.RefreshTokenExpiresAt == null || user.RefreshTokenExpiresAt <= DateTime.UtcNow)
                throw new UnauthorizedAccessException("Refresh token has expired. Please log in again.");

            EnsureAccountAllowed(user);

            var (newRefreshToken, newHash) = GenerateRefreshToken();
            var rotated = await _userRepo.TryRotateRefreshTokenAsync(
                user.Id, oldHash, newHash, DateTime.UtcNow.AddDays(RefreshTokenDays));

            if (!rotated)
            {
                await _userRepo.RevokeRefreshTokensAsync(user.Id);
                throw new UnauthorizedAccessException("Refresh token has already been used. Please log in again.");
            }
            return BuildLoginResponse(user, newRefreshToken);
        }

        public async Task LogoutAsync(string refreshToken)
        {
            if (string.IsNullOrWhiteSpace(refreshToken))
                return;

            await _userRepo.RevokeByTokenHashAsync(HashToken(refreshToken));
        }

        public async Task ForgotPasswordAsync(string email)
        {
            var value = email?.Trim().ToLowerInvariant() ?? string.Empty;
            if (!IsValidEmail(value))
                throw new ArgumentException("Invalid email format.");

            var user = await _userRepo.GetByEmailAsync(value);
            if (user == null || !IsAccountAllowed(user))
                return;

            var now = DateTime.UtcNow;
            var expiresAt = now.AddMinutes(ResetCodeMinutes);

            // Mã cũ được phép thay khi nó đã gửi hơn ResetCodeCooldownSeconds giây.
            // sentAt = expiresAt - ResetCodeMinutes  =>  cho phép khi expiresAt <= now + ResetCodeMinutes - cooldown
            var cooldownThreshold = expiresAt.AddSeconds(-ResetCodeCooldownSeconds);

            var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");

            if (!await _userRepo.TrySetResetCodeAsync(
                    user.Id, HashPasscode(user.Id, code), expiresAt, cooldownThreshold))
                return; // đang trong cooldown, request khác đã gửi mã

            try
            {
                await _emailSender.SendAsync(
                    user.Email,
                    "Your password reset passcode",
                    $"Your passcode is {code}. It expires in {ResetCodeMinutes} minutes. " +
                    "If you did not request a password reset, you can ignore this email.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send the password reset passcode to user {UserId}", user.Id);
            }
        }

        public async Task<string> VerifyPasscodeAsync(string email, string passcode)
        {
            var value = email?.Trim().ToLowerInvariant() ?? string.Empty;
            if (!IsValidEmail(value))
                throw new ArgumentException("Invalid email format.");

            var code = passcode?.Trim() ?? string.Empty;

            var user = await _userRepo.GetByEmailAsync(value);

            if (user == null ||
                !IsAccountAllowed(user) ||
                string.IsNullOrEmpty(user.ResetCodeHash) ||
                user.ResetCodeExpiresAt == null ||
                user.ResetCodeExpiresAt <= DateTime.UtcNow ||
                user.ResetCodeAttempts >= ResetCodeMaxAttempts)
            {
                throw new ArgumentException(InvalidPasscodeMessage);
            }

            // Tính lượt thử trước khi so mã (atomic) để request song song không vượt giới hạn.
            if (!await _userRepo.TryReserveResetAttemptAsync(user.Id, ResetCodeMaxAttempts))
                throw new ArgumentException(InvalidPasscodeMessage);

            var expected = Encoding.UTF8.GetBytes(user.ResetCodeHash);
            var actual = Encoding.UTF8.GetBytes(HashPasscode(user.Id, code));
            var formatOk = code.Length == 6 && code.All(char.IsDigit);

            if (!formatOk || !CryptographicOperations.FixedTimeEquals(expected, actual))
            {
                throw new ArgumentException(InvalidPasscodeMessage);
            }

            var consumed = await _userRepo.TryConsumeResetCodeAsync(
                user.Id, user.ResetCodeHash, DateTime.UtcNow, ResetCodeMaxAttempts);
            if (!consumed)
                throw new ArgumentException(InvalidPasscodeMessage);

            return CreateResetToken(user);
        }

        public async Task ResetPasswordAsync(string resetToken, string newPassword)
        {
            var (userId, fingerprint) = ReadResetToken(resetToken);

            var user = await _userRepo.GetByIdAsync(userId);

            if (user == null ||
                !IsAccountAllowed(user) ||
                !string.Equals(PasswordFingerprint(user), fingerprint, StringComparison.Ordinal))
            {
                throw new UnauthorizedAccessException(ResetSessionExpiredMessage);
            }

            PasswordPolicy.Validate(newPassword);

            user.PasswordHash = _hasher.HashPassword(user, newPassword);
            user.UpdatedAt = DateTime.UtcNow;
            ClearRefreshToken(user);
            ClearResetCode(user);

            await _userRepo.UpdateAsync(user);
        }

        public async Task ChangePasswordAsync(Guid userId, string oldPassword, string newPassword)
        {
            if (string.IsNullOrWhiteSpace(oldPassword) || string.IsNullOrWhiteSpace(newPassword))
                throw new ArgumentException("Current password and new password are required.");

            var user = await _userRepo.GetByIdAsync(userId)
                       ?? throw new KeyNotFoundException("User not found.");

            if (!VerifyPassword(user, user.PasswordHash, oldPassword))
                throw new ArgumentException("Current password is incorrect.");

            PasswordPolicy.Validate(newPassword);

            user.PasswordHash = _hasher.HashPassword(user, newPassword);
            user.UpdatedAt = DateTime.UtcNow;

            ClearRefreshToken(user);
            ClearResetCode(user);

            await _userRepo.UpdateAsync(user);
        }


        private async Task<Users> CreatePlayerFromGoogleAsync(string email, GoogleUserInfo info)
        {
            var role = await _roleRepo.GetByNameAsync(PlayerRole)
                       ?? throw new InvalidOperationException($"Role '{PlayerRole}' is not configured.");

            var name = Truncate(NormalizeText(info.Name), 255);
            var newUser = new Users
            {
                Name = name.Length == 0 ? null : name,
                Email = email,
                AvatarUrl = info.Picture,
                Status = UserStatus.Active
            };
            newUser.UserRoles.Add(new UserRoles { UserId = newUser.Id, RoleId = role.Id });

            try
            {
                await _userRepo.AddAsync(newUser);
            }
            catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
            {
                var existing = await _userRepo.GetByEmailAsync(email)
                               ?? throw new InvalidOperationException("This email cannot be used to sign in.");
                EnsureAccountAllowed(existing);
                return existing;
            }

            await TryNotifyRegistrationAsync(newUser.Id);

            return await _userRepo.GetByIdAsync(newUser.Id)
                   ?? throw new InvalidOperationException("Unable to load the new account.");
        }

        private async Task<LoginResponseDto> IssueTokensAsync(Users user)
        {
            var (refreshToken, refreshHash) = GenerateRefreshToken();

            user.RefreshTokenHash = refreshHash;
            user.PreviousRefreshTokenHash = null;
            user.RefreshTokenExpiresAt = DateTime.UtcNow.AddDays(RefreshTokenDays);
            await _userRepo.UpdateAsync(user);

            return BuildLoginResponse(user, refreshToken);
        }

        private async Task TryNotifyRegistrationAsync(Guid userId)
        {
            try
            {
                await _notificationService.NotifyRegistrationSucceededAsync(userId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Registration notification failed for user {UserId}", userId);
            }
        }

        private static string ResolveRoleName(string? role)
        {
            var value = role?.Trim() ?? string.Empty;

            if (value.Equals(AdminRole, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("The Admin role cannot be selected.");
            if (value.Equals(PlayerRole, StringComparison.OrdinalIgnoreCase))
                return PlayerRole;
            if (value.Equals(OwnerRole, StringComparison.OrdinalIgnoreCase))
                return OwnerRole;

            throw new ArgumentException("Invalid role. Choose Player or Owner.");
        }

        private static bool IsAccountAllowed(Users user)
        {
            return user.Status != UserStatus.Pending &&
                   user.Status != UserStatus.Suspended &&
                   user.Status != UserStatus.Rejected &&
                   user.Status != UserStatus.Inactive &&
                   user.Status != UserStatus.Deleted;
        }

        private static void EnsureAccountAllowed(Users user)
        {
            switch (user.Status)
            {
                case UserStatus.Pending:
                    throw new UnauthorizedAccessException("Your account is awaiting admin approval.");
                case UserStatus.Suspended:
                    throw new UnauthorizedAccessException("Your account has been suspended.");
                case UserStatus.Rejected:
                    throw new UnauthorizedAccessException("Your account registration was rejected.");
                case UserStatus.Inactive:
                case UserStatus.Deleted:
                    throw new UnauthorizedAccessException("This account has been deleted.");
            }
        }

        private static bool IsValidEmail(string email)
        {
            return !string.IsNullOrWhiteSpace(email) &&
                   email.Length <= 255 &&
                   new EmailAddressAttribute().IsValid(email);
        }

        private bool VerifyPassword(Users user, string? hash, string? password)
        {
            if (string.IsNullOrEmpty(hash) || string.IsNullOrEmpty(password))
                return false;

            return _hasher.VerifyHashedPassword(user, hash, password) != PasswordVerificationResult.Failed;
        }

        private static void ClearRefreshToken(Users user)
        {
            user.RefreshTokenHash = null;
            user.PreviousRefreshTokenHash = null;
            user.RefreshTokenExpiresAt = null;
        }

        private static void ClearResetCode(Users user)
        {
            user.ResetCodeHash = null;
            user.ResetCodeExpiresAt = null;
            user.ResetCodeAttempts = 0;
        }

        private static string NormalizeText(string? input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            return string.Join(' ', input.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        }

        private static string Truncate(string value, int maxLength)
        {
            return value.Length <= maxLength ? value : value.Substring(0, maxLength);
        }

        private LoginResponseDto BuildLoginResponse(Users user, string refreshToken)
        {
            var roles = user.UserRoles
                .Where(ur => ur.Role != null)
                .Select(ur => ur.Role!.RoleName)
                .ToList();

            var (accessToken, expiresAt) = CreateAccessToken(user, roles);

            return new LoginResponseDto
            {
                AccessToken = accessToken,
                RefreshToken = refreshToken,
                ExpiresAt = expiresAt,
                UserId = user.Id,
                Name = user.Name ?? string.Empty,
                Roles = roles,
                Status = user.Status.ToString()
            };
        }


        private string AccessAudience => _config["Jwt:Audience"] ?? string.Empty;

        private string ResetAudience => AccessAudience + ":password-reset";

        private (string Token, DateTime ExpiresAt) CreateAccessToken(Users user, List<string> roles)
        {
            var credentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(GetJwtKey())),
                SecurityAlgorithms.HmacSha256);

            var claims = new List<Claim>
            {
                new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new(ClaimTypes.Email, user.Email),
                new(ClaimTypes.Name, user.Name ?? user.Email)
            };
            claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));

            var minutes = _config.GetValue<int?>("Jwt:AccessTokenMinutes") ?? DefaultAccessTokenMinutes;
            var now = DateTime.UtcNow;
            var expiresAt = now.AddMinutes(minutes);

            var jwt = new JwtSecurityToken(
                issuer: _config["Jwt:Issuer"],
                audience: AccessAudience,
                claims: claims,
                notBefore: now,
                expires: expiresAt,
                signingCredentials: credentials);

            return (new JwtSecurityTokenHandler().WriteToken(jwt), expiresAt);
        }

        private string CreateResetToken(Users user)
        {
            var credentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(GetJwtKey())),
                SecurityAlgorithms.HmacSha256);

            var claims = new List<Claim>
            {
                new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new("purpose", ResetPurpose),
                new("ph", PasswordFingerprint(user))
            };

            var now = DateTime.UtcNow;
            var jwt = new JwtSecurityToken(
                issuer: _config["Jwt:Issuer"],
                audience: ResetAudience,
                claims: claims,
                notBefore: now,
                expires: now.AddMinutes(ResetTokenMinutes),
                signingCredentials: credentials);

            return new JwtSecurityTokenHandler().WriteToken(jwt);
        }

        private (Guid UserId, string Fingerprint) ReadResetToken(string? token)
        {
            if (string.IsNullOrWhiteSpace(token))
                throw new UnauthorizedAccessException(ResetSessionExpiredMessage);

            try
            {
                new JwtSecurityTokenHandler().ValidateToken(token, GetValidationParameters(ResetAudience), out var validated);

                var jwt = (JwtSecurityToken)validated;
                var purpose = jwt.Claims.FirstOrDefault(c => c.Type == "purpose")?.Value;
                var subject = jwt.Claims.FirstOrDefault(c => c.Type == JwtRegisteredClaimNames.Sub)?.Value;
                var fingerprint = jwt.Claims.FirstOrDefault(c => c.Type == "ph")?.Value;

                if (purpose != ResetPurpose || !Guid.TryParse(subject, out var userId) || string.IsNullOrEmpty(fingerprint))
                    throw new UnauthorizedAccessException(ResetSessionExpiredMessage);

                return (userId, fingerprint);
            }
            catch (UnauthorizedAccessException)
            {
                throw;
            }
            catch (Exception)
            {
                throw new UnauthorizedAccessException(ResetSessionExpiredMessage);
            }
        }

        private TokenValidationParameters GetValidationParameters(string audience)
        {
            return new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(GetJwtKey())),
                ValidateIssuer = true,
                ValidIssuer = _config["Jwt:Issuer"],
                ValidateAudience = true,
                ValidAudience = audience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero
            };
        }

        private string GetJwtKey()
        {
            var key = _config["Jwt:Key"];
            if (string.IsNullOrWhiteSpace(key))
                throw new InvalidOperationException("Jwt:Key is not configured.");
            return key;
        }
        private static (string Token, string Hash) GenerateRefreshToken()
        {
            var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
            return (token, HashToken(token));
        }

        private static string HashToken(string token)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }

        private string HashPasscode(Guid userId, string code)
        {
            var key = Encoding.UTF8.GetBytes(GetJwtKey());
            var data = Encoding.UTF8.GetBytes($"{userId:N}:{code}");
            return Convert.ToHexString(HMACSHA256.HashData(key, data)).ToLowerInvariant();
        }

        private static string PasswordFingerprint(Users user)
        {
            return HashToken(user.PasswordHash ?? string.Empty).Substring(0, 16);
        }
    }
}
