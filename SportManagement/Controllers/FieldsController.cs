using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportManagement.DTOs.Availability.Responses;
using SportManagement.DTOs.Common.Requests;
using SportManagement.DTOs.Fields;
using SportManagement.DTOs.Page;
using SportManagement.Extensions;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

// ADDED: Public field browsing and availability, plus owner field management and Close Field (Figure 22).
/// <summary>Field endpoints for players and owners.</summary>
[ApiController]
[Route("api/fields")]
public sealed class FieldsController : ControllerBase
{
    private readonly IFieldService _fieldService;
    private readonly IAvailabilityService _availabilityService;

    public FieldsController(IFieldService fieldService, IAvailabilityService availabilityService)
    {
        _fieldService = fieldService;
        _availabilityService = availabilityService;
    }

    // public

    /// <summary>Lists Active fields, optionally of one sport center and one field type.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResultDto<FieldResponseDto>>> GetActive(
        [FromQuery] Guid? sportCenterId, [FromQuery] string? fieldType, [FromQuery] PaginationParams parameters)
        => Ok(sportCenterId.HasValue
            ? await _fieldService.GetActiveByCenterAsync(sportCenterId.Value, parameters, fieldType)
            : await _fieldService.GetActiveAsync(parameters, fieldType));

    /// <summary>Gets an Active field.</summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<FieldResponseDto>> GetById(Guid id)
    {
        var field = await _fieldService.GetActiveByIdAsync(id);
        return field is null ? NotFound() : Ok(field);
    }

    /// <summary>Gets the free and taken slots of a field on a date.</summary>
    [HttpGet("{id:guid}/availability")]
    public async Task<ActionResult<FieldAvailabilityDto>> GetAvailability(Guid id, [FromQuery, Required] DateOnly? date)
    {
        // RULE: The query parameter is required; [ApiController] returns 400 when it is missing instead of using a default value.
        var availability = await _availabilityService.GetFieldAvailabilityAsync(id, date!.Value.ToDateTime(TimeOnly.MinValue));
        return availability is null ? NotFound() : Ok(availability);
    }

    // owner

    /// <summary>Lists the fields of one of the signed-in owner's sport centers.</summary>
    [Authorize(Roles = "Owner")]
    [HttpGet("mine")]
    public async Task<ActionResult<IEnumerable<FieldResponseDto>>> GetMine([FromQuery, Required] Guid? sportCenterId)
        => Ok(await _fieldService.GetByCenterForOwnerAsync(sportCenterId!.Value, User.GetUserId()));

    /// <summary>Gets one of the signed-in owner's fields.</summary>
    [Authorize(Roles = "Owner")]
    [HttpGet("mine/{id:guid}")]
    public async Task<ActionResult<FieldResponseDto>> GetMineById(Guid id)
    {
        var field = await _fieldService.GetOwnerFieldAsync(id, User.GetUserId());
        return field is null ? NotFound() : Ok(field);
    }

    /// <summary>Creates a field in one of the owner's sport centers.</summary>
    [Authorize(Roles = "Owner")]
    [HttpPost]
    public async Task<ActionResult<FieldResponseDto>> Create([FromBody] CreateFieldDto request)
    {
        var field = await _fieldService.CreateAsync(User.GetUserId(), request);
        return CreatedAtAction(nameof(GetMineById), new { id = field.Id }, field);
    }

    /// <summary>Updates one of the owner's fields.</summary>
    [Authorize(Roles = "Owner")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<FieldResponseDto>> Update(Guid id, [FromBody] UpdateFieldDto request)
        => Ok(await _fieldService.UpdateAsync(id, User.GetUserId(), request));

    /// <summary>Removes one of the owner's fields; refused while it has upcoming Confirmed bookings.</summary>
    [Authorize(Roles = "Owner")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        await _fieldService.DeleteAsync(id, User.GetUserId());
        return NoContent();
    }

    /// <summary>Closes a field and starts Smart Booking Recovery for its upcoming bookings (Figure 22).</summary>
    [Authorize(Roles = "Owner")]
    [HttpPost("{id:guid}/close")]
    public async Task<ActionResult<FieldClosureResultDto>> Close(Guid id, [FromBody] ReasonRequestDto request)
        => Ok(await _fieldService.CloseAsync(id, User.GetUserId(), request.Reason));

    /// <summary>Puts a field in Maintenance back to Active.</summary>
    [Authorize(Roles = "Owner")]
    [HttpPost("{id:guid}/reactivate")]
    public async Task<IActionResult> Reactivate(Guid id)
    {
        await _fieldService.ReactivateAsync(id, User.GetUserId());
        return NoContent();
    }
}
