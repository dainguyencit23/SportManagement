using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportManagement.DTOs.Common.Requests;
using SportManagement.DTOs.Page;
using SportManagement.DTOs.Users;
using SportManagement.Extensions;
using SportManagement.Models;
using SportManagement.Services.Implements;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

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

    [HttpGet("me")]
    public async Task<ActionResult<UserResponseDto>> GetMe()
    {
        var user = await _userService.GetByIdAsync(User.GetUserId());
        return user is null ? NotFound() : Ok(user);
    }

    [HttpPut("me")]
    public async Task<ActionResult<UserResponseDto>> UpdateMe([FromBody] UpdateUserDto request) => Ok(await _userService.UpdateProfileAsync(User.GetUserId(), request));

    // multipart/form-data: "file" (JPG/PNG/WEBP, max 5 MB). Uploads a new avatar or replaces the current one.
    [HttpPut("me/avatar")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(ImageFileRules.MaxBytes + 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = ImageFileRules.MaxBytes + 1024 * 1024)]
    public async Task<ActionResult<UserResponseDto>> UploadAvatar([FromForm] ImageUploadRequestDto request)
        => Ok(await _userService.UpdateAvatarAsync(User.GetUserId(), request.File));

    [HttpDelete("me/avatar")]
    public async Task<ActionResult<UserResponseDto>> RemoveAvatar()
        => Ok(await _userService.RemoveAvatarAsync(User.GetUserId()));

    [AllowAnonymous]
    [HttpGet("email-available")]
    public async Task<IActionResult> IsEmailAvailable([FromQuery] string email)
    {
        Guid? excludeUserId = User.TryGetUserId(out var userId) ? userId : null;
        return Ok(new { available = await _userService.IsEmailAvailableAsync(email, excludeUserId) });
    }

    [AllowAnonymous]
    [HttpGet("phone-available")]
    public async Task<IActionResult> IsPhoneAvailable([FromQuery] string phone)
    {
        Guid? excludeUserId = User.TryGetUserId(out var userId) ? userId : null;
        return Ok(new { available = await _userService.IsPhoneAvailableAsync(phone, excludeUserId) });
    }

    [Authorize(Roles = "Admin")]
    [HttpGet]
    public async Task<ActionResult<PagedResultDto<UserResponseDto>>> Search([FromQuery] string? keyword, [FromQuery] UserStatus? status, [FromQuery] string? role, [FromQuery] PaginationParams parameters) => Ok(await _userService.SearchAsync(keyword, status, role, parameters));

    [Authorize(Roles = "Admin")]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<UserResponseDto>> GetById(Guid id)
    {
        var user = await _userService.GetByIdAsync(id);
        return user is null ? NotFound() : Ok(user);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:guid}/status")]
    public async Task<IActionResult> SetStatus(Guid id, [FromBody] SetUserStatusRequestDto request)
    {
        await _userService.SetStatusAsync(User.GetUserId(), id, request.Status!.Value, request.Reason);
        return NoContent();
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        await _userService.DeleteAsync(User.GetUserId(), id);
        return NoContent();
    }
}
