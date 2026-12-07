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
    private const int MinResults = 1;
    private const int MaxResults = 20;

    private readonly IBookingRecoveryService _bookingRecoveryService;

    public BookingRecoveriesController(IBookingRecoveryService bookingRecoveryService)
    {
        _bookingRecoveryService = bookingRecoveryService;
    }

    [Authorize(Roles = "Owner")]
    [HttpPost]
    public async Task<ActionResult<RecoveryOptionResponseDto>> Create([FromBody] CreateBookingRecoveryDto request) => Ok(await _bookingRecoveryService.CreateRecoveryAsync(User.GetUserId(), request));

    [Authorize(Roles = "Owner,Player")]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<RecoveryOptionResponseDto>> GetById(Guid id)
    {
        var recovery = await _bookingRecoveryService.GetByIdAsync(id, User.GetUserId());
        if (recovery is null)
            return NotFound();
        return Ok(new RecoveryOptionResponseDto
        {
            RecoveryId = recovery.Id,
            BookingId = recovery.BookingId,
            Reason = recovery.Reason,
            Status = recovery.Status,
            ExpiresAt = recovery.ExpiresAt
        });
    }

    [Authorize(Roles = "Player")]
    [HttpGet("{id:guid}/options")]
    public async Task<ActionResult<RecoveryOptionResponseDto>> GetOptions(Guid id, [FromQuery] decimal? maxPrice, [FromQuery] Guid? preferredSportCenterId, [FromQuery] int maxResults = 5)
    {
        if (maxResults is < MinResults or > MaxResults)
            throw new ArgumentException($"maxResults must be between {MinResults} and {MaxResults}", nameof(maxResults));
        if (maxPrice < 0)
            throw new ArgumentException("maxPrice cannot be negative", nameof(maxPrice));
        var result = await _bookingRecoveryService.GetRecoveryOptionsAsync(id, User.GetUserId(), new RecoverySearchCriteriaDto
        {
            RecoveryId = id,
            MaxPrice = maxPrice,
            PreferredSportCenterId = preferredSportCenterId,
            MaxResults = maxResults
        });
        return result is null ? NotFound() : Ok(result);
    }

    [Authorize(Roles = "Player")]
    [HttpPost("{id:guid}/accept")]
    public async Task<ActionResult<RecoveryResultDto>> Accept(Guid id, [FromBody] SelectRecoveryOptionRequestDto request)
    {
        if (request.SelectedOptionId is not { } selectedOptionId || selectedOptionId == Guid.Empty)
            throw new ArgumentException("SelectedOptionId is required", nameof(request));
        var result = await _bookingRecoveryService.AcceptAsync(User.GetUserId(), new AcceptRecoveryDto
        {
            RecoveryId = id,
            SelectedOptionId = selectedOptionId
        });
        return result.IsSuccess ? Ok(result) : Conflict(result);
    }

    [Authorize(Roles = "Player")]
    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<RecoveryResultDto>> Reject(Guid id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] OptionalReasonRequestDto? request)
    {
        var dto = new RejectRecoveryDto
        {
            RecoveryId = id,
            Reason = string.IsNullOrWhiteSpace(request?.Reason) ? null : request.Reason.Trim()
        };
        var result = await _bookingRecoveryService.RejectAsync(User.GetUserId(), dto);
        return Ok(result);
    }
}
