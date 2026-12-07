using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportManagement.DTOs.Common.Requests;
using SportManagement.DTOs.Page;
using SportManagement.DTOs.Refunds.Requests;
using SportManagement.DTOs.Refunds.Responses;
using SportManagement.Extensions;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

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

    [HttpGet("mine")]
    public async Task<ActionResult<PagedResultDto<RefundDetailDto>>> GetMine([FromQuery] PaginationParams pagination)
        => Ok(await _refundService.GetByUserIdAsync(User.GetUserId(), pagination));

    [HttpGet("by-booking/{bookingId:guid}")]
    public async Task<ActionResult<IReadOnlyList<RefundDetailDto>>> GetByBooking(Guid bookingId)
        => Ok(await _refundService.GetByBookingIdAsync(bookingId, User.GetUserId()));

    [Authorize(Roles = "Owner")]
    [HttpGet("pending")]
    public async Task<ActionResult<PagedResultDto<PendingRefundRequestDto>>> GetPending([FromQuery] PaginationParams pagination)
        => Ok(await _refundService.GetPendingByOwnerAsync(User.GetUserId(), pagination));

    [Authorize(Roles = "Owner")]
    [HttpGet("failed")]
    public async Task<ActionResult<PagedResultDto<PendingRefundRequestDto>>> GetFailed([FromQuery] PaginationParams pagination)
        => Ok(await _refundService.GetFailedByOwnerAsync(User.GetUserId(), pagination));

    [Authorize(Roles = "Owner")]
    [HttpGet("resolved")]
    public async Task<ActionResult<PagedResultDto<PendingRefundRequestDto>>> GetResolved([FromQuery] PaginationParams pagination)
        => Ok(await _refundService.GetResolvedByOwnerAsync(User.GetUserId(), pagination));

    [Authorize(Roles = "Owner")]
    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<RefundDetailDto>> Approve(Guid id)
        => Ok(await _refundService.ApproveAsync(new ApproveRefundDto { RefundId = id, OwnerId = User.GetUserId() }));

    [Authorize(Roles = "Owner")]
    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<RefundDetailDto>> Reject(Guid id, [FromBody] ReasonRequestDto request)
        => Ok(await _refundService.RejectAsync(new RejectRefundDto
        {
            RefundId = id,
            OwnerId = User.GetUserId(),
            RejectReason = request.Reason
        }));

    [Authorize(Roles = "Owner")]
    [HttpPost("{id:guid}/retry")]
    public async Task<ActionResult<RefundDetailDto>> Retry(Guid id)
        => Ok(await _refundService.RetryFailedAsync(id, User.GetUserId()));
}
