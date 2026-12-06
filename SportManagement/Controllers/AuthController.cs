using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportManagement.DTOs.Authentication;
using SportManagement.DTOs.Authentication.Requests;
using SportManagement.Extensions;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    [HttpPost("register")]
    public async Task<ActionResult<RegisterResponseDto>> Register([FromBody] RegisterRequestDto request) => Ok(await _authService.RegisterAsync(request));

    [HttpPost("login")]
    public async Task<ActionResult<LoginResponseDto>> Login([FromBody] LoginRequestDto request) => Ok(await _authService.LoginAsync(request));

    [HttpPost("google")]
    public async Task<ActionResult<LoginResponseDto>> LoginWithGoogle([FromBody] GoogleLoginRequestDto request) => Ok(await _authService.LoginWithGoogleAsync(request.IdToken));
    [HttpPost("refresh")]
    public async Task<ActionResult<LoginResponseDto>> Refresh([FromBody] RefreshTokenRequestDto request) => Ok(await _authService.RefreshTokenAsync(request.RefreshToken));

    [HttpPost("logout")]
    public async Task<IActionResult> Logout([FromBody] LogoutRequestDto request)
    {
        await _authService.LogoutAsync(request.RefreshToken);
        return NoContent();
    }

    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequestDto request)
    {
        await _authService.ForgotPasswordAsync(request.Email);
        return Ok(new { message = "Please wait for the code." });
    }

    [HttpPost("verify-passcode")]
    public async Task<IActionResult> VerifyPasscode([FromBody] VerifyPasscodeRequestDto request) => Ok(new { resetToken = await _authService.VerifyPasscodeAsync(request.Email, request.Passcode) });

    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequestDto request)
    {
        await _authService.ResetPasswordAsync(request.ResetToken, request.NewPassword);
        return NoContent();
    }

    [Authorize]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequestDto request)
    {
        await _authService.ChangePasswordAsync(User.GetUserId(), request.CurrentPassword, request.NewPassword);
        return NoContent();
    }
}
