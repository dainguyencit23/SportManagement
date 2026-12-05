using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportManagement.DTOs.Common.Requests;
using SportManagement.DTOs.Page;
using SportManagement.DTOs.Refunds.Requests;
using SportManagement.DTOs.Refunds.Responses;
using SportManagement.Extensions;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

// ADDED: Refund history for players and owners, and the owner review of pending refunds.
// RULE: There is no endpoint to create a refund. A player refund is created by cancelling the booking
// (POST /api/bookings/{id}/cancel), and Incident, CourtClosure and Recovery refunds are created by the system.
// A direct create endpoint would let a player be refunded while keeping the booking.
/// <summary>Refund endpoints.</summary>
[ApiController]
[Route("api/refunds")]
[Authorize]
public sealed class RefundsController : ControllerBase
{
    private readonly IRefundService _refundService;

    public RefundsController(IRefundService refundService)
    {
        _refundService = refundService;
    }

    /// <summary>Lists the signed-in player's refunds.</summary>
    [HttpGet("mine")]
    public async Task<ActionResult<PagedResultDto<RefundDetailDto>>> GetMine([FromQuery] PaginationParams pagination)
        => Ok(await _refundService.GetByUserIdAsync(User.GetUserId(), pagination));

    /// <summary>Lists the refunds of a booking; allowed for its player and the sport center owner.</summary>
    [HttpGet("by-booking/{bookingId:guid}")]
    public async Task<ActionResult<IReadOnlyList<RefundDetailDto>>> GetByBooking(Guid bookingId)
        => Ok(await _refundService.GetByBookingIdAsync(bookingId, User.GetUserId()));

    // owner

    /// <summary>Lists refund requests waiting for the signed-in owner's review (Owner).</summary>
    [Authorize(Roles = "Owner")]
    [HttpGet("pending")]
    public async Task<ActionResult<PagedResultDto<PendingRefundRequestDto>>> GetPending([FromQuery] PaginationParams pagination)
        => Ok(await _refundService.GetPendingByOwnerAsync(User.GetUserId(), pagination));

    // ADDED: Failed refunds for the owner's retry list.
    /// <summary>Lists failed refunds of the signed-in owner's sport centers (Owner).</summary>
    [Authorize(Roles = "Owner")]
    [HttpGet("failed")]
    public async Task<ActionResult<PagedResultDto<PendingRefundRequestDto>>> GetFailed([FromQuery] PaginationParams pagination)
        => Ok(await _refundService.GetFailedByOwnerAsync(User.GetUserId(), pagination));

    /// <summary>Approves a Pending refund and sends it to the gateway (Owner).</summary>
    [Authorize(Roles = "Owner")]
    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<RefundDetailDto>> Approve(Guid id)
        // RULE: The owner id always comes from the token, never from the request body.
        => Ok(await _refundService.ApproveAsync(new ApproveRefundDto { RefundId = id, OwnerId = User.GetUserId() }));

    /// <summary>Rejects a Pending refund with a reason (Owner).</summary>
    [Authorize(Roles = "Owner")]
    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<RefundDetailDto>> Reject(Guid id, [FromBody] ReasonRequestDto request)
        => Ok(await _refundService.RejectAsync(new RejectRefundDto
        {
            RefundId = id,
            OwnerId = User.GetUserId(),
            RejectReason = request.Reason
        }));

    /// <summary>Retries a Failed refund (Owner).</summary>
    [Authorize(Roles = "Owner")]
    [HttpPost("{id:guid}/retry")]
    public async Task<ActionResult<RefundDetailDto>> Retry(Guid id)
        => Ok(await _refundService.RetryFailedAsync(id, User.GetUserId()));
}
