using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SportManagement.DTOs.BookingRecoveries.Requests;
using SportManagement.DTOs.BookingRecoveries.Responses;
using SportManagement.DTOs.Common.Requests;
using SportManagement.Extensions;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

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

    [Authorize(Roles = "Owner")]
    [HttpPost]
    public async Task<ActionResult<RecoveryOptionResponseDto>> Create([FromBody] CreateBookingRecoveryDto request)
        => Ok(await _bookingRecoveryService.CreateRecoveryAsync(User.GetUserId(), request));

    [HttpGet("{id:guid}/options")]
    public async Task<ActionResult<RecoveryOptionResponseDto>> GetOptions(
        Guid id,
        [FromQuery] decimal? maxPrice,
        [FromQuery] Guid? preferredSportCenterId,
        [FromQuery] int maxResults = 5)
    {
        var options = await _bookingRecoveryService.GetRecoveryOptionsAsync(id, User.GetUserId(), new RecoverySearchCriteriaDto
        {
            RecoveryId = id,
            MaxPrice = maxPrice,
            PreferredSportCenterId = preferredSportCenterId,
            MaxResults = maxResults
        });
        return options is null ? NotFound() : Ok(options);
    }

    [HttpPost("{id:guid}/accept")]
    public async Task<ActionResult<RecoveryResultDto>> Accept(Guid id, [FromBody] SelectRecoveryOptionRequestDto request)
        => Ok(await _bookingRecoveryService.AcceptAsync(User.GetUserId(), new AcceptRecoveryDto
        {
            RecoveryId = id,
            SelectedOptionId = request.SelectedOptionId!.Value
        }));

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<RecoveryResultDto>> Reject(Guid id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] OptionalReasonRequestDto? request)
        => Ok(await _bookingRecoveryService.RejectAsync(User.GetUserId(), new RejectRecoveryDto
        {
            RecoveryId = id,
            Reason = request?.Reason
        }));
}
