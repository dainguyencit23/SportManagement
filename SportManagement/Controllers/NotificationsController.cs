using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportManagement.DTOs.Notifications.Requests;
using SportManagement.DTOs.Notifications.Responses;
using SportManagement.DTOs.Page;
using SportManagement.Extensions;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

[ApiController]
[Route("api/notifications")]
[Authorize]
public sealed class NotificationsController : ControllerBase
{
    private readonly INotificationService _notificationService;

    public NotificationsController(INotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    [HttpGet("mine")]
    public async Task<ActionResult<NotificationListResponseDto>> GetMine([FromQuery] PaginationParams pagination)
        => Ok(await _notificationService.GetByUserIdAsync(User.GetUserId(), pagination.PageNumber, pagination.PageSize));

    [HttpGet("unread-count")]
    public async Task<IActionResult> GetUnreadCount()
        => Ok(new { unreadCount = await _notificationService.GetUnreadCountAsync(User.GetUserId()) });

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<NotificationDto>> GetById(Guid id)
    {
        var notification = await _notificationService.GetByIdAsync(id, User.GetUserId());
        return notification is null ? NotFound() : Ok(notification);
    }

    [HttpPost("{id:guid}/read")]
    public async Task<IActionResult> MarkAsRead(Guid id)
    {
        var updated = await _notificationService.MarkAsReadAsync(User.GetUserId(), new MarkNotificationAsReadDto { NotificationId = id });
        return updated ? NoContent() : NotFound();
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllAsRead()
        => Ok(new { markedCount = await _notificationService.MarkAllAsReadAsync(User.GetUserId()) });
}