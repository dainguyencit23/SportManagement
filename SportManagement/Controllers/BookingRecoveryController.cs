using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportManagement.DTOs.BookingRecoveries.Requests;
using SportManagement.DTOs.BookingRecoveries.Responses;
using SportManagement.DTOs.Fields.Requests;
using SportManagement.DTOs.Fields.Responses;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

/// Exposes owner and player booking recovery operations.
[ApiController]
[Authorize]
[Route("api/booking-recoveries")]
public sealed class BookingRecoveryController : ControllerBase
{
    private readonly IRecoveryOptionService _recoveryOptionService;
    private readonly IBookingRecoveryService _bookingRecoveryService;

    /// Creates the recovery controller.
    public BookingRecoveryController(
        IRecoveryOptionService recoveryOptionService,
        IBookingRecoveryService bookingRecoveryService)
    {
        _recoveryOptionService = recoveryOptionService;
        _bookingRecoveryService = bookingRecoveryService;
    }

    /// Returns the active replacement options for a recovery.
    [HttpGet("{recoveryId:guid}/options")]
    public async Task<ActionResult<RecoveryOptionResponseDto>> GetOptions(Guid recoveryId)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized(new ProblemDetails { Title = "Unauthorized", Detail = "A valid user identity is required." });

        try
        {
            return Ok(await _recoveryOptionService.GetOffersAsync(userId, recoveryId));
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(new ProblemDetails { Title = "Not found", Detail = exception.Message });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }

    /// Returns recovery options for a booking owned by the current player.
    [HttpGet("bookings/{bookingId:guid}/options")]
    public async Task<ActionResult<RecoveryOptionResponseDto>> GetOptionsByBooking(Guid bookingId)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized(new ProblemDetails { Title = "Unauthorized", Detail = "A valid user identity is required." });

        try
        {
            var result = await _recoveryOptionService.GetOffersByBookingAsync(userId, bookingId);
            return result == null ? NoContent() : Ok(result);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new ProblemDetails { Title = "Invalid request", Detail = exception.Message });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }

    /// Accepts a replacement option and returns a VNPay URL when an additional payment is required.
    [HttpPost("accept")]
    public async Task<ActionResult<RecoveryResultDto>> AcceptOption([FromBody] AcceptRecoveryDto request)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized(new ProblemDetails { Title = "Unauthorized", Detail = "A valid user identity is required." });

        var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString();
        if (string.IsNullOrWhiteSpace(clientIp))
            return BadRequest(new ProblemDetails { Title = "Invalid request", Detail = "The client IP address is unavailable." });

        try
        {
            return Ok(await _recoveryOptionService.AcceptOptionAsync(userId, request, clientIp));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new ProblemDetails { Title = "Invalid request", Detail = exception.Message });
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(new ProblemDetails { Title = "Not found", Detail = exception.Message });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new ProblemDetails { Title = "Conflict", Detail = exception.Message });
        }
    }

    /// Rejects an available recovery offer, cancels the booking, and requests a refund of net paid.
    [HttpPost("reject")]
    public async Task<ActionResult<RecoveryResultDto>> RejectRecovery([FromBody] RejectRecoveryDto request)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized(new ProblemDetails { Title = "Unauthorized", Detail = "A valid user identity is required." });

        try
        {
            return Ok(await _recoveryOptionService.RejectRecoveryAsync(userId, request));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new ProblemDetails { Title = "Invalid request", Detail = exception.Message });
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(new ProblemDetails { Title = "Not found", Detail = exception.Message });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new ProblemDetails { Title = "Conflict", Detail = exception.Message });
        }
    }

    /// Resends the existing recovery-options notification without creating a duplicate notification.
    [HttpPost("{recoveryId:guid}/notifications/resend")]
    public async Task<IActionResult> ResendRecoveryOptionsNotification(Guid recoveryId)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized(new ProblemDetails { Title = "Unauthorized", Detail = "A valid user identity is required." });

        try
        {
            var sent = await _recoveryOptionService.ResendRecoveryOptionsNotificationAsync(userId, recoveryId);
            return sent
                ? NoContent()
                : StatusCode(StatusCodes.Status503ServiceUnavailable,
                    new ProblemDetails { Title = "Notification unavailable", Detail = "The notification could not be sent. Please retry." });
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new ProblemDetails { Title = "Invalid request", Detail = exception.Message });
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(new ProblemDetails { Title = "Not found", Detail = exception.Message });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new ProblemDetails { Title = "Conflict", Detail = exception.Message });
        }
    }

    /// Closes an owner's field and starts recovery for affected upcoming bookings.
    [HttpPost("fields/close")]
    public async Task<ActionResult<CloseFieldResultDto>> CloseField([FromBody] CloseFieldDto request)
    {
        if (!TryGetUserId(out var ownerId))
            return Unauthorized(new ProblemDetails { Title = "Unauthorized", Detail = "A valid user identity is required." });

        try
        {
            return Ok(await _bookingRecoveryService.CloseFieldAsync(ownerId, request));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new ProblemDetails { Title = "Invalid request", Detail = exception.Message });
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(new ProblemDetails { Title = "Not found", Detail = exception.Message });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new ProblemDetails { Title = "Conflict", Detail = exception.Message });
        }
    }

    /// Creates replacement options for one of the owner's confirmed bookings.
    [HttpPost("bookings/{bookingId:guid}/options")]
    public async Task<ActionResult<RecoveryResultDto>> FindReplacementOptions(
        Guid bookingId,
        [FromBody] CreateBookingRecoveryDto request)
    {
        if (!TryGetUserId(out var ownerId))
            return Unauthorized(new ProblemDetails { Title = "Unauthorized", Detail = "A valid user identity is required." });

        if (request.BookingId != bookingId)
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid request",
                Detail = "The booking ID in the route must match the booking ID in the request body."
            });

        try
        {
            return Ok(await _bookingRecoveryService.FindReplacementOptionsAsync(
                ownerId, bookingId, request.Reason));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new ProblemDetails { Title = "Invalid request", Detail = exception.Message });
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(new ProblemDetails { Title = "Not found", Detail = exception.Message });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new ProblemDetails { Title = "Conflict", Detail = exception.Message });
        }
    }

    private bool TryGetUserId(out Guid userId)
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out userId) && userId != Guid.Empty;
    }
}
