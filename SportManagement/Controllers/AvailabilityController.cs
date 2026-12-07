using Microsoft.AspNetCore.Mvc;
using SportManagement.DTOs.Availability.Responses;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

[ApiController]
[Route("api")]
public sealed class AvailabilityController : ControllerBase
{
    private readonly IAvailabilityService _availabilityService;

    public AvailabilityController(IAvailabilityService availabilityService)
    {
        _availabilityService = availabilityService;
    }

    [HttpGet("fields/{fieldId:guid}/availability")]
    public async Task<ActionResult<FieldAvailabilityDto>> GetFieldAvailability(Guid fieldId, [FromQuery] DateOnly date)
    {
        var availability = await _availabilityService.GetFieldAvailabilityAsync(fieldId, date.ToDateTime(TimeOnly.MinValue));
        return availability is null ? NotFound() : Ok(availability);
    }

    [HttpGet("sport-centers/{sportCenterId:guid}/availability")]
    public async Task<ActionResult<IEnumerable<FieldAvailabilityDto>>> GetCenterAvailability(Guid sportCenterId, [FromQuery] DateOnly date, [FromQuery] string? fieldType)
        => Ok(await _availabilityService.GetCenterAvailabilityAsync(sportCenterId, date.ToDateTime(TimeOnly.MinValue), fieldType));
}
