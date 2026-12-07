using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportManagement.DTOs.Page;
using SportManagement.DTOs.Reviews;
using SportManagement.Extensions;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

[ApiController]
[Route("api/reviews")]
public sealed class ReviewsController : ControllerBase
{
    private readonly IReviewService _reviewService;

    public ReviewsController(IReviewService reviewService)
    {
        _reviewService = reviewService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResultDto<ReviewResponseDto>>> Search([FromQuery] Guid? sportCenterId, [FromQuery] int? rating, [FromQuery] string? keyword, [FromQuery] PaginationParams parameters) => Ok(await _reviewService.SearchAsync(sportCenterId, rating, keyword, parameters));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ReviewResponseDto>> GetById(Guid id)
    {
        var review = await _reviewService.GetByIdAsync(id);
        return review is null ? NotFound() : Ok(review);
    }

    [HttpGet("~/api/sport-centers/{sportCenterId:guid}/rating-summary")]
    public async Task<ActionResult<RatingSummary>> GetRatingSummary(Guid sportCenterId) => Ok(await _reviewService.GetRatingSummaryAsync(sportCenterId));

    [Authorize]
    [HttpGet("mine")]
    public async Task<ActionResult<PagedResultDto<ReviewResponseDto>>> GetMine([FromQuery] PaginationParams parameters) => Ok(await _reviewService.GetMineAsync(User.GetUserId(), parameters));

    [Authorize]
    [HttpPost]
    public async Task<ActionResult<ReviewResponseDto>> Create([FromBody] CreateReviewDto request)
    {
        var review = await _reviewService.CreateAsync(User.GetUserId(), request);
        return CreatedAtAction(nameof(GetById), new { id = review.Id }, review);
    }

    [Authorize]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ReviewResponseDto>> Update(Guid id, [FromBody] UpdateReviewDto request) => Ok(await _reviewService.UpdateAsync(id, User.GetUserId(), request));

    [Authorize]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        await _reviewService.DeleteAsync(id, User.GetUserId());
        return NoContent();
    }

    [Authorize(Roles = "Owner")]
    [HttpGet("~/api/sport-centers/mine/{sportCenterId:guid}/reviews")]
    public async Task<ActionResult<PagedResultDto<ReviewResponseDto>>> GetBySportCenterForOwner(Guid sportCenterId, [FromQuery] int? rating, [FromQuery] string? keyword, [FromQuery] PaginationParams parameters) => Ok(await _reviewService.GetBySportCenterForOwnerAsync(sportCenterId, User.GetUserId(), rating, keyword, parameters));

    [Authorize(Roles = "Admin")]
    [HttpDelete("admin/{id:guid}")]
    public async Task<IActionResult> ModerateDelete(Guid id)
    {
        await _reviewService.ModerateDeleteAsync(id, User.GetUserId());
        return NoContent();
    }
}
