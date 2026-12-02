using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportManagement.DTOs.Availability.Responses;
using SportManagement.DTOs.Common.Requests;
using SportManagement.DTOs.Page;
using SportManagement.DTOs.SportCenters;
using SportManagement.Extensions;
using SportManagement.Models;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

// ADDED: Public browsing ("api/sport-centers"), owner management ("mine") and admin moderation ("admin").
/// <summary>Sport center endpoints for players, owners and administrators.</summary>
[ApiController]
[Route("api/sport-centers")]
public sealed class SportCentersController : ControllerBase
{
    private readonly ISportCenterService _sportCenterService;
    private readonly IAvailabilityService _availabilityService;

    public SportCentersController(ISportCenterService sportCenterService, IAvailabilityService availabilityService)
    {
        _sportCenterService = sportCenterService;
        _availabilityService = availabilityService;
    }

    // public

    /// <summary>Searches Active sport centers by keyword.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResultDto<SportCenterResponseDto>>> Search(
        [FromQuery] string? keyword, [FromQuery] PaginationParams parameters)
        => Ok(await _sportCenterService.SearchActiveAsync(keyword, parameters));

    /// <summary>Gets an Active sport center.</summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<SportCenterResponseDto>> GetById(Guid id)
    {
        var center = await _sportCenterService.GetActiveDetailAsync(id);
        return center is null ? NotFound() : Ok(center);
    }

    // RULE: date is required; [ApiController] returns 400 when it is missing instead of using a default value.
    /// <summary>Gets the free and taken slots of every field in the center on a date.</summary>
    [HttpGet("{id:guid}/availability")]
    public async Task<ActionResult<IEnumerable<FieldAvailabilityDto>>> GetAvailability(
        Guid id, [FromQuery, Required] DateOnly? date, [FromQuery] string? fieldType)
        => Ok(await _availabilityService.GetCenterAvailabilityAsync(id, date!.Value.ToDateTime(TimeOnly.MinValue), fieldType));

    // owner

    /// <summary>Lists the signed-in owner's sport centers.</summary>
    [Authorize(Roles = "Owner")]
    [HttpGet("mine")]
    public async Task<ActionResult<IEnumerable<SportCenterResponseDto>>> GetMine()
        => Ok(await _sportCenterService.GetByOwnerAsync(User.GetUserId()));

    /// <summary>Gets one of the signed-in owner's sport centers.</summary>
    [Authorize(Roles = "Owner")]
    [HttpGet("mine/{id:guid}")]
    public async Task<ActionResult<SportCenterResponseDto>> GetMineById(Guid id)
    {
        var center = await _sportCenterService.GetOwnerDetailAsync(id, User.GetUserId());
        return center is null ? NotFound() : Ok(center);
    }

    /// <summary>Creates a sport center for the signed-in owner.</summary>
    [Authorize(Roles = "Owner")]
    [HttpPost]
    public async Task<ActionResult<SportCenterResponseDto>> Create([FromBody] CreateSportCenterDto request)
    {
        var center = await _sportCenterService.CreateAsync(User.GetUserId(), request);
        return CreatedAtAction(nameof(GetMineById), new { id = center.Id }, center);
    }

    /// <summary>Updates one of the signed-in owner's sport centers.</summary>
    [Authorize(Roles = "Owner")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<SportCenterResponseDto>> Update(Guid id, [FromBody] UpdateSportCenterDto request)
        => Ok(await _sportCenterService.UpdateAsync(id, User.GetUserId(), request));

    /// <summary>Deletes one of the signed-in owner's sport centers.</summary>
    [Authorize(Roles = "Owner")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        await _sportCenterService.DeleteAsync(id, User.GetUserId());
        return NoContent();
    }

    /// <summary>Adds an image URL to one of the owner's sport centers.</summary>
    [Authorize(Roles = "Owner")]
    [HttpPost("{id:guid}/images")]
    public async Task<IActionResult> AddImage(Guid id, [FromBody] ImageUrlRequestDto request)
    {
        await _sportCenterService.AddImageAsync(id, User.GetUserId(), request.ImageUrl);
        return NoContent();
    }

    /// <summary>Removes an image from one of the owner's sport centers.</summary>
    [Authorize(Roles = "Owner")]
    [HttpDelete("{id:guid}/images/{imageId:guid}")]
    public async Task<IActionResult> RemoveImage(Guid id, Guid imageId)
    {
        await _sportCenterService.RemoveImageAsync(id, User.GetUserId(), imageId);
        return NoContent();
    }

    // admin

    // RULE: SearchForAdminAsync and GetByIdForAdminAsync take no admin id, so the role check lives on the endpoint.
    /// <summary>Searches sport centers of any status (Admin).</summary>
    [Authorize(Roles = "Admin")]
    [HttpGet("admin")]
    public async Task<ActionResult<PagedResultDto<SportCenterResponseDto>>> SearchForAdmin(
        [FromQuery] string? keyword, [FromQuery] SportCenterStatus? status, [FromQuery] PaginationParams parameters)
        => Ok(await _sportCenterService.SearchForAdminAsync(keyword, status, parameters));

    /// <summary>Gets a sport center of any status (Admin).</summary>
    [Authorize(Roles = "Admin")]
    [HttpGet("admin/{id:guid}")]
    public async Task<ActionResult<SportCenterResponseDto>> GetByIdForAdmin(Guid id)
    {
        var center = await _sportCenterService.GetByIdForAdminAsync(id);
        return center is null ? NotFound() : Ok(center);
    }

    /// <summary>Suspends a sport center, cancelling and refunding its upcoming bookings (Admin, Figure 36e).</summary>
    [Authorize(Roles = "Admin")]
    [HttpPost("{id:guid}/suspend")]
    public async Task<IActionResult> Suspend(Guid id)
        => Ok(new { cancelledBookings = await _sportCenterService.SuspendAsync(id, User.GetUserId()) });

    /// <summary>Reactivates a Suspended sport center (Admin).</summary>
    [Authorize(Roles = "Admin")]
    [HttpPost("{id:guid}/reactivate")]
    public async Task<IActionResult> Reactivate(Guid id)
    {
        await _sportCenterService.ReactivateAsync(id, User.GetUserId());
        return NoContent();
    }
}
