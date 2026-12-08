using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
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
    public async Task<ActionResult<FieldAvailabilityDto>> GetFieldAvailability(Guid fieldId, [FromQuery, BindRequired] DateOnly date)
    {
        if (IsPastDate(date))
            return Problem(statusCode: StatusCodes.Status400BadRequest, detail: "Date cannot be in the past");
        var availability = await _availabilityService.GetFieldAvailabilityAsync(fieldId, date.ToDateTime(TimeOnly.MinValue));
        return availability is null ? Problem(statusCode: StatusCodes.Status404NotFound, detail: "Field not found or not available for booking") : Ok(availability);
    }

    [HttpGet("sport-centers/{sportCenterId:guid}/availability")]
    public async Task<ActionResult<IEnumerable<FieldAvailabilityDto>>> GetCenterAvailability(Guid sportCenterId, [FromQuery, BindRequired] DateOnly date, [FromQuery] string? fieldType)
    {
        if (IsPastDate(date))
            return Problem(statusCode: StatusCodes.Status400BadRequest, detail: "Date cannot be in the past");
        return Ok(await _availabilityService.GetCenterAvailabilityAsync(sportCenterId, date.ToDateTime(TimeOnly.MinValue), fieldType));
    }

    private static bool IsPastDate(DateOnly date) => date < DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
}