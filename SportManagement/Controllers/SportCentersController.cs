using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportManagement.DTOs.Common.Requests;
using SportManagement.DTOs.Page;
using SportManagement.DTOs.SportCenters;
using SportManagement.Extensions;
using SportManagement.Models;
using SportManagement.Services.Implements;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

[ApiController]
[Route("api/sport-centers")]
public sealed class SportCentersController : ControllerBase
{
    private readonly ISportCenterService _sportCenterService;

    public SportCentersController(ISportCenterService sportCenterService)
    {
        _sportCenterService = sportCenterService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResultDto<SportCenterResponseDto>>> Search([FromQuery] string? keyword, [FromQuery] string? fieldType, [FromQuery] PaginationParams parameters) => Ok(await _sportCenterService.SearchActiveAsync(keyword, parameters, fieldType));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<SportCenterResponseDto>> GetById(Guid id)
    {
        var center = await _sportCenterService.GetActiveDetailAsync(id);
        return center is null ? NotFound() : Ok(center);
    }

    [Authorize(Roles = "Owner")]
    [HttpGet("mine")]
    public async Task<ActionResult<IEnumerable<SportCenterResponseDto>>> GetMine() => Ok(await _sportCenterService.GetByOwnerAsync(User.GetUserId()));

    [Authorize(Roles = "Owner")]
    [HttpGet("mine/{id:guid}")]
    public async Task<ActionResult<SportCenterResponseDto>> GetMineById(Guid id)
    {
        var center = await _sportCenterService.GetOwnerDetailAsync(id, User.GetUserId());
        return center is null ? NotFound() : Ok(center);
    }

    [Authorize(Roles = "Owner")]
    [HttpPost]
    public async Task<ActionResult<SportCenterResponseDto>> Create([FromBody] CreateSportCenterDto request)
    {
        var center = await _sportCenterService.CreateAsync(User.GetUserId(), request);
        return CreatedAtAction(nameof(GetMineById), new { id = center.Id }, center);
    }

    [Authorize(Roles = "Owner")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<SportCenterResponseDto>> Update(Guid id, [FromBody] UpdateSportCenterDto request) => Ok(await _sportCenterService.UpdateAsync(id, User.GetUserId(), request));

    [Authorize(Roles = "Owner")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        await _sportCenterService.DeleteAsync(id, User.GetUserId());
        return NoContent();
    }

    [Authorize(Roles = "Owner")]
    [HttpPost("{id:guid}/images")]
    public async Task<IActionResult> AddImage(Guid id, [FromBody] ImageUrlRequestDto request)
    {
        await _sportCenterService.AddImageAsync(id, User.GetUserId(), request.ImageUrl);
        return NoContent();
    }

    // multipart/form-data: one or more "files" (JPG/PNG/WEBP, max 5 MB each, max 10 per request).
    [Authorize(Roles = "Owner")]
    [HttpPost("{id:guid}/images/upload")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(ImageFileRules.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = ImageFileRules.MaxRequestBytes)]
    public async Task<ActionResult<IReadOnlyList<SportCenterImageDto>>> UploadImages(Guid id, [FromForm] ImagesUploadRequestDto request)
        => Ok(await _sportCenterService.UploadImagesAsync(id, User.GetUserId(), request.Files));

    // multipart/form-data: "file". Replaces the image in place; the image id stays the same.
    [Authorize(Roles = "Owner")]
    [HttpPut("{id:guid}/images/{imageId:guid}")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(ImageFileRules.MaxBytes + 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = ImageFileRules.MaxBytes + 1024 * 1024)]
    public async Task<ActionResult<SportCenterImageDto>> ReplaceImage(Guid id, Guid imageId, [FromForm] ImageUploadRequestDto request)
        => Ok(await _sportCenterService.ReplaceImageAsync(id, User.GetUserId(), imageId, request.File));

    [Authorize(Roles = "Owner")]
    [HttpDelete("{id:guid}/images/{imageId:guid}")]
    public async Task<IActionResult> RemoveImage(Guid id, Guid imageId)
    {
        await _sportCenterService.RemoveImageAsync(id, User.GetUserId(), imageId);
        return NoContent();
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("admin")]
    public async Task<ActionResult<PagedResultDto<SportCenterResponseDto>>> SearchForAdmin([FromQuery] string? keyword, [FromQuery] SportCenterStatus? status, [FromQuery] PaginationParams parameters) => Ok(await _sportCenterService.SearchForAdminAsync(keyword, status, parameters));

    [Authorize(Roles = "Admin")]
    [HttpGet("admin/{id:guid}")]
    public async Task<ActionResult<SportCenterResponseDto>> GetByIdForAdmin(Guid id)
    {
        var center = await _sportCenterService.GetByIdForAdminAsync(id);
        return center is null ? NotFound() : Ok(center);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("{id:guid}/suspend")]
    public async Task<IActionResult> Suspend(Guid id, [FromBody] ReasonRequestDto request)
    {
        var cancelledBookingIds = await _sportCenterService.SuspendAsync(id, User.GetUserId(), request.Reason);
        if (cancelledBookingIds is null)
            return Conflict(new { message = "The sport center changed while it was being suspended. Please try again." });
        return Ok(new { cancelledBookingIds });
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("{id:guid}/reactivate")]
    public async Task<IActionResult> Reactivate(Guid id)
    {
        await _sportCenterService.ReactivateAsync(id, User.GetUserId());
        return NoContent();
    }
}
