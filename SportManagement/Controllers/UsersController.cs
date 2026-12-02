using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportManagement.DTOs.Common.Requests;
using SportManagement.DTOs.Page;
using SportManagement.DTOs.Users;
using SportManagement.Extensions;
using SportManagement.Models;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

// ADDED: Profile endpoints for every signed-in user and account management for administrators.
/// <summary>User profile and admin user-management endpoints.</summary>
[ApiController]
[Route("api/users")]
[Authorize]
public sealed class UsersController : ControllerBase
{
    private readonly IUserService _userService;

    public UsersController(IUserService userService)
    {
        _userService = userService;
    }

    /// <summary>Gets the signed-in user's profile.</summary>
    [HttpGet("me")]
    public async Task<ActionResult<UserResponseDto>> GetMe()
    {
        var user = await _userService.GetByIdAsync(User.GetUserId());
        return user is null ? NotFound() : Ok(user);
    }

    /// <summary>Updates the signed-in user's name, phone number and avatar.</summary>
    [HttpPut("me")]
    public async Task<ActionResult<UserResponseDto>> UpdateMe([FromBody] UpdateUserDto request)
        => Ok(await _userService.UpdateProfileAsync(User.GetUserId(), request));

    /// <summary>Checks whether an email address is free, for the registration form.</summary>
    [AllowAnonymous]
    [HttpGet("email-available")]
    public async Task<IActionResult> IsEmailAvailable([FromQuery] string email)
        => Ok(new { available = await _userService.IsEmailAvailableAsync(email) });

    /// <summary>Checks whether a phone number is free, for the registration form.</summary>
    [AllowAnonymous]
    [HttpGet("phone-available")]
    public async Task<IActionResult> IsPhoneAvailable([FromQuery] string phone)
        => Ok(new { available = await _userService.IsPhoneAvailableAsync(phone) });

    // admin

    // RULE: SearchAsync and GetByIdAsync take no admin id, so the role check lives on the endpoint.
    /// <summary>Searches users by keyword, status and role (Admin).</summary>
    [Authorize(Roles = "Admin")]
    [HttpGet]
    public async Task<ActionResult<PagedResultDto<UserResponseDto>>> Search(
        [FromQuery] string? keyword,
        [FromQuery] UserStatus? status,
        [FromQuery] string? role,
        [FromQuery] PaginationParams parameters)
        => Ok(await _userService.SearchAsync(keyword, status, role, parameters));

    /// <summary>Gets any user's profile (Admin).</summary>
    [Authorize(Roles = "Admin")]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<UserResponseDto>> GetById(Guid id)
    {
        var user = await _userService.GetByIdAsync(id);
        return user is null ? NotFound() : Ok(user);
    }

    /// <summary>Changes a user's status, e.g. approves a Pending owner or suspends an account (Admin).</summary>
    [Authorize(Roles = "Admin")]
    [HttpPut("{id:guid}/status")]
    public async Task<IActionResult> SetStatus(Guid id, [FromBody] SetUserStatusRequestDto request)
    {
        await _userService.SetStatusAsync(User.GetUserId(), id, request.Status!.Value, request.Reason);
        return NoContent();
    }

    /// <summary>Deletes a user account (Admin).</summary>
    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        await _userService.DeleteAsync(User.GetUserId(), id);
        return NoContent();
    }
}
