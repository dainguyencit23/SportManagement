using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportManagement.DTOs.Authentication;
using SportManagement.DTOs.Authentication.Requests;
using SportManagement.Extensions;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

// ADDED: Registration, login, token refresh and password recovery.
/// <summary>Authentication endpoints. Errors are mapped to HTTP status codes by GlobalExceptionHandler.</summary>
[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    /// <summary>Registers a Player or Owner account.</summary>
    [HttpPost("register")]
    public async Task<ActionResult<RegisterResponseDto>> Register([FromBody] RegisterRequestDto request)
        => Ok(await _authService.RegisterAsync(request));

    /// <summary>Signs in with email and password and returns the access and refresh tokens.</summary>
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponseDto>> Login([FromBody] LoginRequestDto request)
        => Ok(await _authService.LoginAsync(request));

    /// <summary>Signs in with a Google ID token.</summary>
    [HttpPost("google")]
    public async Task<ActionResult<LoginResponseDto>> LoginWithGoogle([FromBody] GoogleLoginRequestDto request)
        => Ok(await _authService.LoginWithGoogleAsync(request.IdToken));

    /// <summary>Exchanges a refresh token for a new token pair.</summary>
    [HttpPost("refresh")]
    public async Task<ActionResult<LoginResponseDto>> Refresh([FromBody] RefreshTokenRequestDto request)
        => Ok(await _authService.RefreshTokenAsync(request.RefreshToken));

    /// <summary>Revokes a refresh token.</summary>
    [HttpPost("logout")]
    public async Task<IActionResult> Logout([FromBody] LogoutRequestDto request)
    {
        await _authService.LogoutAsync(request.RefreshToken);
        return NoContent();
    }

    /// <summary>Sends a password-reset passcode to the email address.</summary>
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequestDto request)
    {
        await _authService.ForgotPasswordAsync(request.Email);
        // RULE: The same answer is returned whether or not the email exists, so the endpoint cannot be used to find accounts.
        return Ok(new { message = "If the email is registered, a passcode has been sent." });
    }

    /// <summary>Checks the emailed passcode and returns a short-lived reset token.</summary>
    [HttpPost("verify-passcode")]
    public async Task<IActionResult> VerifyPasscode([FromBody] VerifyPasscodeRequestDto request)
        => Ok(new { resetToken = await _authService.VerifyPasscodeAsync(request.Email, request.Passcode) });

    /// <summary>Sets a new password with the reset token from verify-passcode.</summary>
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequestDto request)
    {
        await _authService.ResetPasswordAsync(request.ResetToken, request.NewPassword);
        return NoContent();
    }

    /// <summary>Changes the signed-in user's password.</summary>
    [Authorize]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequestDto request)
    {
        await _authService.ChangePasswordAsync(User.GetUserId(), request.CurrentPassword, request.NewPassword);
        return NoContent();
    }
}
