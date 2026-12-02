using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportManagement.DTOs.Notifications.Requests;
using SportManagement.DTOs.Notifications.Responses;
using SportManagement.Extensions;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

// ADDED: The signed-in user's notification inbox. New notifications are also pushed live through /hubs/notifications.
// RULE: Notifications are created only by the services, so there is no endpoint to create one.
/// <summary>Notification endpoints.</summary>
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

    /// <summary>Lists the signed-in user's notifications.</summary>
    [HttpGet]
    public async Task<ActionResult<NotificationListResponseDto>> GetMine([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 10)
        => Ok(await _notificationService.GetByUserIdAsync(User.GetUserId(), pageNumber, pageSize));

    /// <summary>Counts the signed-in user's unread notifications.</summary>
    [HttpGet("unread-count")]
    public async Task<IActionResult> GetUnreadCount()
        => Ok(new { count = await _notificationService.GetUnreadCountAsync(User.GetUserId()) });

    /// <summary>Gets one of the signed-in user's notifications.</summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<NotificationDto>> GetById(Guid id)
    {
        var notification = await _notificationService.GetByIdAsync(id, User.GetUserId());
        return notification is null ? NotFound() : Ok(notification);
    }

    /// <summary>Marks one notification as read.</summary>
    [HttpPost("{id:guid}/read")]
    public async Task<IActionResult> MarkAsRead(Guid id)
    {
        var marked = await _notificationService.MarkAsReadAsync(User.GetUserId(), new MarkNotificationAsReadDto { NotificationId = id });
        return marked ? NoContent() : NotFound();
    }

    /// <summary>Marks all of the signed-in user's notifications as read.</summary>
    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllAsRead()
        => Ok(new { marked = await _notificationService.MarkAllAsReadAsync(User.GetUserId()) });
}
