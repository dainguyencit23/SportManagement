using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportManagement.DTOs.Bookings.Requests;
using SportManagement.DTOs.Bookings.Responses;
using SportManagement.DTOs.Common.Requests;
using SportManagement.DTOs.Page;
using SportManagement.DTOs.Refunds.Responses;
using SportManagement.Extensions;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

[ApiController]
[Route("api/bookings")]
[Authorize]
public sealed class BookingsController : ControllerBase
{
    private readonly IBookingService _bookingService;
    private readonly IRefundService _refundService;

    public BookingsController(IBookingService bookingService, IRefundService refundService)
    {
        _bookingService = bookingService;
        _refundService = refundService;
    }

    [HttpPost]
    public async Task<ActionResult<BookingDetailDto>> Create([FromBody] CreateBookingDto request)
    {
        var booking = await _bookingService.CreateAsync(User.GetUserId(), request);
        return CreatedAtAction(nameof(GetById), new { id = booking.Id }, booking);
    }

    [HttpGet("mine")]
    public async Task<ActionResult<PagedResultDto<BookingResponseDto>>> GetMine([FromQuery] PaginationParams pagination)
        => Ok(await _bookingService.GetByUserAsync(User.GetUserId(), pagination));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<BookingDetailDto>> GetById(Guid id)
        => Ok(await _bookingService.GetByIdAsync(id, User.GetUserId()));

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<BookingDetailDto>> Update(Guid id, [FromBody] UpdateBookingDto request)
        => Ok(await _bookingService.UpdateAsync(id, User.GetUserId(), request));

    [HttpGet("{id:guid}/cancellation-eligibility")]
    public async Task<ActionResult<BookingCancellationEligibilityDto>> CanCancel(Guid id)
        => Ok(await _bookingService.CanCancelAsync(id, User.GetUserId()));

    [HttpGet("{id:guid}/refund-quote")]
    public async Task<ActionResult<CancellationRefundQuoteDto>> GetRefundQuote(Guid id)
    {
        await _bookingService.GetByIdAsync(id, User.GetUserId());
        return Ok(await _refundService.GetCancellationRefundQuoteAsync(id));
    }

    [HttpPost("{id:guid}/cancel")]
    public async Task<ActionResult<BookingDetailDto>> Cancel(Guid id, [FromBody] ReasonRequestDto request)
        => Ok(await _bookingService.CancelAsync(id, User.GetUserId(), request.Reason));

    [Authorize(Roles = "Owner")]
    [HttpGet("owner")]
    public async Task<ActionResult<PagedResultDto<OwnerBookingRowDto>>> GetForOwner([FromQuery] OwnerBookingQueryDto query)
        => Ok(await _bookingService.GetByOwnerAsync(User.GetUserId(), query));

    [Authorize(Roles = "Admin")]
    [HttpGet("admin")]
    public async Task<ActionResult<PagedResultDto<OwnerBookingRowDto>>> GetForAdmin([FromQuery] OwnerBookingQueryDto query)
        => Ok(await _bookingService.GetForAdminAsync(query));

    [Authorize(Roles = "Owner")]
    [HttpGet("owner/by-code/{code}")]
    public async Task<ActionResult<OwnerBookingRowDto>> GetForOwnerByCode(string code)
        => Ok(await _bookingService.GetByCheckInCodeAsync(User.GetUserId(), code));

    [Authorize(Roles = "Owner")]
    [HttpPost("{id:guid}/confirm")]
    public async Task<ActionResult<BookingDetailDto>> Confirm(Guid id)
        => Ok(await _bookingService.ConfirmAsync(id, User.GetUserId()));

    [Authorize(Roles = "Owner")]
    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<BookingDetailDto>> Reject(Guid id, [FromBody] ReasonRequestDto request)
        => Ok(await _bookingService.RejectAsync(id, User.GetUserId(), request.Reason));

    [Authorize(Roles = "Owner")]
    [HttpPost("{id:guid}/check-in")]
    public async Task<ActionResult<BookingResponseDto>> CheckIn(Guid id, [FromBody] CheckInRequestDto request)
        => Ok(await _bookingService.CheckInAsync(id, User.GetUserId(), request.CheckInCode));

    [Authorize(Roles = "Owner")]
    [HttpPost("{id:guid}/complete")]
    public async Task<ActionResult<BookingDetailDto>> Complete(Guid id)
        => Ok(await _bookingService.CompleteAsync(id, User.GetUserId()));

    [Authorize(Roles = "Owner")]
    [HttpPost("{id:guid}/no-show")]
    public async Task<ActionResult<BookingDetailDto>> MarkNoShow(Guid id)
        => Ok(await _bookingService.MarkNoShowAsync(id, User.GetUserId()));

    [Authorize(Roles = "Owner")]
    [HttpPost("{id:guid}/owner-cancel")]
    public async Task<ActionResult<BookingDetailDto>> CancelByOwner(Guid id, [FromBody] ReasonRequestDto request)
        => Ok(await _bookingService.CancelByOwnerAsync(id, User.GetUserId(), request.Reason));

    [Authorize(Roles = "Admin")]
    [HttpGet]
    public async Task<ActionResult<PagedResultDto<BookingResponseDto>>> GetAll([FromQuery] PaginationParams pagination)
        => Ok(await _bookingService.GetAllAsync(pagination));
}
