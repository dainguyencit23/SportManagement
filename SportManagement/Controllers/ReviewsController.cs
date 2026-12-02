using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportManagement.DTOs.Page;
using SportManagement.DTOs.Reviews;
using SportManagement.Extensions;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

// ADDED: Public reviews and ratings, player reviews of completed bookings, owner reading and admin moderation.
/// <summary>Review endpoints.</summary>
[ApiController]
[Route("api/reviews")]
public sealed class ReviewsController : ControllerBase
{
    private readonly IReviewService _reviewService;

    public ReviewsController(IReviewService reviewService)
    {
        _reviewService = reviewService;
    }

    // public

    /// <summary>Searches reviews, optionally of one sport center, by rating and keyword.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResultDto<ReviewResponseDto>>> Search(
        [FromQuery] Guid? sportCenterId, [FromQuery] int? rating, [FromQuery] string? keyword, [FromQuery] PaginationParams parameters)
        => Ok(await _reviewService.SearchAsync(sportCenterId, rating, keyword, parameters));

    /// <summary>Gets a review.</summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ReviewResponseDto>> GetById(Guid id)
    {
        var review = await _reviewService.GetByIdAsync(id);
        return review is null ? NotFound() : Ok(review);
    }

    /// <summary>Gets the average rating and review count of a sport center.</summary>
    [HttpGet("summary/{sportCenterId:guid}")]
    public async Task<ActionResult<RatingSummary>> GetRatingSummary(Guid sportCenterId)
        => Ok(await _reviewService.GetRatingSummaryAsync(sportCenterId));

    // player

    /// <summary>Reviews a Completed booking of the signed-in player.</summary>
    [Authorize]
    [HttpPost]
    public async Task<ActionResult<ReviewResponseDto>> Create([FromBody] CreateReviewDto request)
    {
        var review = await _reviewService.CreateAsync(User.GetUserId(), request);
        return CreatedAtAction(nameof(GetById), new { id = review.Id }, review);
    }

    /// <summary>Updates the signed-in player's review.</summary>
    [Authorize]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ReviewResponseDto>> Update(Guid id, [FromBody] UpdateReviewDto request)
        => Ok(await _reviewService.UpdateAsync(id, User.GetUserId(), request));

    /// <summary>Deletes the signed-in player's review.</summary>
    [Authorize]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        await _reviewService.DeleteAsync(id, User.GetUserId());
        return NoContent();
    }

    // owner

    /// <summary>Lists the reviews of one of the signed-in owner's sport centers (Owner).</summary>
    [Authorize(Roles = "Owner")]
    [HttpGet("owner")]
    public async Task<ActionResult<PagedResultDto<ReviewResponseDto>>> GetForOwner(
        [FromQuery, Required] Guid? sportCenterId, [FromQuery] int? rating, [FromQuery] string? keyword, [FromQuery] PaginationParams parameters)
        => Ok(await _reviewService.GetBySportCenterForOwnerAsync(sportCenterId!.Value, User.GetUserId(), rating, keyword, parameters));

    // admin

    /// <summary>Removes any review that breaks the rules (Admin).</summary>
    [Authorize(Roles = "Admin")]
    [HttpDelete("admin/{id:guid}")]
    public async Task<IActionResult> ModerateDelete(Guid id)
    {
        await _reviewService.ModerateDeleteAsync(id, User.GetUserId());
        return NoContent();
    }
}
