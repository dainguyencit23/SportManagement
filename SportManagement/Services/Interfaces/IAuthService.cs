using SportManagement.DTOs.Authentication;

namespace SportManagement.Services.Interfaces
{
    public interface IAuthService
    {
        Task<RegisterResponseDto> RegisterAsync(RegisterRequestDto request);
        Task<LoginResponseDto> LoginAsync(LoginRequestDto request);
        Task<LoginResponseDto> LoginWithGoogleAsync(string idToken);
        Task<bool> ValidateTokenAsync(string token);
        Task<LoginResponseDto> RefreshTokenAsync(string refreshToken);
        Task LogoutAsync(string refreshToken);
        Task ForgotPasswordAsync(string email);
        Task<string> VerifyPasscodeAsync(string email, string passcode);
        Task ResetPasswordAsync(string resetToken, string newPassword);
        Task ChangePasswordAsync(Guid userId, string oldPassword, string newPassword);
    }
}
