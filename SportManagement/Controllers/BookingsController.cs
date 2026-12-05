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

// ADDED: Player booking flow and the owner actions on bookings of their sport centers.
/// <summary>Booking endpoints. The services check who may act on each booking.</summary>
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

    // player

    /// <summary>Creates a Pending booking for the signed-in player.</summary>
    [HttpPost]
    public async Task<ActionResult<BookingDetailDto>> Create([FromBody] CreateBookingDto request)
    {
        var booking = await _bookingService.CreateAsync(User.GetUserId(), request);
        return CreatedAtAction(nameof(GetById), new { id = booking.Id }, booking);
    }

    /// <summary>Lists the signed-in player's bookings.</summary>
    [HttpGet("mine")]
    public async Task<ActionResult<PagedResultDto<BookingResponseDto>>> GetMine([FromQuery] PaginationParams pagination)
        => Ok(await _bookingService.GetByUserAsync(User.GetUserId(), pagination));

    /// <summary>Gets a booking; allowed for its player and the owner of its sport center.</summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<BookingDetailDto>> GetById(Guid id)
        => Ok(await _bookingService.GetByIdAsync(id, User.GetUserId()));

    /// <summary>Changes the field, date or slots of a Pending booking.</summary>
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<BookingDetailDto>> Update(Guid id, [FromBody] UpdateBookingDto request)
        => Ok(await _bookingService.UpdateAsync(id, User.GetUserId(), request));

    /// <summary>Tells the player whether the booking can still be cancelled.</summary>
    [HttpGet("{id:guid}/cancellation-eligibility")]
    public async Task<ActionResult<BookingCancellationEligibilityDto>> CanCancel(Guid id)
        => Ok(await _bookingService.CanCancelAsync(id, User.GetUserId()));

    /// <summary>Shows how much would be refunded if the booking were cancelled now.</summary>
    [HttpGet("{id:guid}/refund-quote")]
    public async Task<ActionResult<CancellationRefundQuoteDto>> GetRefundQuote(Guid id)
    {
        // RULE: The quote service takes no requester, so GetByIdAsync runs first and throws 403/404 for anyone else's booking.
        await _bookingService.GetByIdAsync(id, User.GetUserId());
        return Ok(await _refundService.GetCancellationRefundQuoteAsync(id));
    }

    /// <summary>Cancels the signed-in player's booking; a refund is requested when one is due.</summary>
    [HttpPost("{id:guid}/cancel")]
    public async Task<ActionResult<BookingDetailDto>> Cancel(Guid id, [FromBody] ReasonRequestDto request)
        => Ok(await _bookingService.CancelAsync(id, User.GetUserId(), request.Reason));

    // owner

    // ADDED: Owner booking list and check-in code lookup for the owner portal.
    /// <summary>Lists bookings of the signed-in owner's sport centers (Owner).</summary>
    [Authorize(Roles = "Owner")]
    [HttpGet("owner")]
    public async Task<ActionResult<PagedResultDto<OwnerBookingRowDto>>> GetForOwner([FromQuery] OwnerBookingQueryDto query)
        => Ok(await _bookingService.GetByOwnerAsync(User.GetUserId(), query));

    /// <summary>Lists bookings of all sport centers with player, field and slot details (Admin).</summary>
    [Authorize(Roles = "Admin")]
    [HttpGet("admin")]
    public async Task<ActionResult<PagedResultDto<OwnerBookingRowDto>>> GetForAdmin([FromQuery] OwnerBookingQueryDto query)
        => Ok(await _bookingService.GetForAdminAsync(query));

    /// <summary>Finds a booking of the signed-in owner's sport centers by its check-in code (Owner).</summary>
    [Authorize(Roles = "Owner")]
    [HttpGet("owner/by-code/{code}")]
    public async Task<ActionResult<OwnerBookingRowDto>> GetForOwnerByCode(string code)
        => Ok(await _bookingService.GetByCheckInCodeAsync(User.GetUserId(), code));

    /// <summary>Confirms a Pending booking (Owner).</summary>
    [Authorize(Roles = "Owner")]
    [HttpPost("{id:guid}/confirm")]
    public async Task<ActionResult<BookingDetailDto>> Confirm(Guid id)
        => Ok(await _bookingService.ConfirmAsync(id, User.GetUserId()));

    /// <summary>Rejects a Pending booking (Owner).</summary>
    [Authorize(Roles = "Owner")]
    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<BookingDetailDto>> Reject(Guid id, [FromBody] ReasonRequestDto request)
        => Ok(await _bookingService.RejectAsync(id, User.GetUserId(), request.Reason));

    /// <summary>Checks in the player of a Confirmed booking with the code they show (Owner).</summary>
    [Authorize(Roles = "Owner")]
    [HttpPost("{id:guid}/check-in")]
    public async Task<ActionResult<BookingResponseDto>> CheckIn(Guid id, [FromBody] CheckInRequestDto request)
        => Ok(await _bookingService.CheckInAsync(id, User.GetUserId(), request.CheckInCode));

    /// <summary>Marks a Confirmed booking as Completed (Owner).</summary>
    [Authorize(Roles = "Owner")]
    [HttpPost("{id:guid}/complete")]
    public async Task<ActionResult<BookingDetailDto>> Complete(Guid id)
        => Ok(await _bookingService.CompleteAsync(id, User.GetUserId()));

    /// <summary>Marks a Confirmed booking as NoShow (Owner).</summary>
    [Authorize(Roles = "Owner")]
    [HttpPost("{id:guid}/no-show")]
    public async Task<ActionResult<BookingDetailDto>> MarkNoShow(Guid id)
        => Ok(await _bookingService.MarkNoShowAsync(id, User.GetUserId()));

    /// <summary>Cancels a booking of the owner's sport center and refunds the player (Owner).</summary>
    [Authorize(Roles = "Owner")]
    [HttpPost("{id:guid}/owner-cancel")]
    public async Task<ActionResult<BookingDetailDto>> CancelByOwner(Guid id, [FromBody] ReasonRequestDto request)
        => Ok(await _bookingService.CancelByOwnerAsync(id, User.GetUserId(), request.Reason));

    // admin

    // RULE: GetAllAsync takes no admin id, so the role check lives on the endpoint.
    /// <summary>Lists every booking (Admin).</summary>
    [Authorize(Roles = "Admin")]
    [HttpGet]
    public async Task<ActionResult<PagedResultDto<BookingResponseDto>>> GetAll([FromQuery] PaginationParams pagination)
        => Ok(await _bookingService.GetAllAsync(pagination));
}
