using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SportManagement.DTOs.BookingRecoveries.Requests;
using SportManagement.DTOs.BookingRecoveries.Responses;
using SportManagement.DTOs.Common.Requests;
using SportManagement.Extensions;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

// ADDED: Smart Booking Recovery (Figures 5, 27 and 28). Owners start a recovery for one booking; Close Field starts
// them for every affected booking. The player then sees the replacement options and accepts or rejects them.
/// <summary>Booking recovery endpoints.</summary>
[ApiController]
[Route("api/recoveries")]
[Authorize]
public sealed class BookingRecoveriesController : ControllerBase
{
    private readonly IBookingRecoveryService _bookingRecoveryService;

    public BookingRecoveriesController(IBookingRecoveryService bookingRecoveryService)
    {
        _bookingRecoveryService = bookingRecoveryService;
    }

    /// <summary>Starts a recovery for one Confirmed booking of the owner's sport center (Owner).</summary>
    [Authorize(Roles = "Owner")]
    [HttpPost]
    public async Task<ActionResult<RecoveryOptionResponseDto>> Create([FromBody] CreateBookingRecoveryDto request)
        => Ok(await _bookingRecoveryService.CreateRecoveryAsync(User.GetUserId(), request));

    /// <summary>Gets the replacement options of the signed-in player's recovery, with optional filters.</summary>
    [HttpGet("{id:guid}/options")]
    public async Task<ActionResult<RecoveryOptionResponseDto>> GetOptions(
        Guid id,
        [FromQuery] TimeOnly? preferredStartTime,
        [FromQuery] decimal? maxPrice,
        [FromQuery] Guid? preferredSportCenterId,
        [FromQuery] int maxResults = 5)
    {
        var options = await _bookingRecoveryService.GetRecoveryOptionsAsync(id, User.GetUserId(), new RecoverySearchCriteriaDto
        {
            RecoveryId = id,
            PreferredStartTime = preferredStartTime,
            MaxPrice = maxPrice,
            PreferredSportCenterId = preferredSportCenterId,
            MaxResults = maxResults
        });

        // RULE: The service returns null when the recovery does not exist or belongs to another player.
        return options is null ? NotFound() : Ok(options);
    }

    /// <summary>Moves the booking to the chosen replacement field; a cheaper option refunds the difference.</summary>
    [HttpPost("{id:guid}/accept")]
    public async Task<ActionResult<RecoveryResultDto>> Accept(Guid id, [FromBody] SelectRecoveryOptionRequestDto request)
        => Ok(await _bookingRecoveryService.AcceptAsync(User.GetUserId(), new AcceptRecoveryDto
        {
            RecoveryId = id,
            SelectedOptionId = request.SelectedOptionId!.Value
        }));

    /// <summary>Rejects all options; the booking is cancelled and fully refunded.</summary>
    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<RecoveryResultDto>> Reject(Guid id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] OptionalReasonRequestDto? request)
        => Ok(await _bookingRecoveryService.RejectAsync(User.GetUserId(), new RejectRecoveryDto
        {
            RecoveryId = id,
            Reason = request?.Reason
        }));
}
