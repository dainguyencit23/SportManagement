using Microsoft.AspNetCore.Mvc;
using SportManagement.DTOs.Availability.Responses;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

// ADDED: Read-only access to the fixed time slots used when booking.
/// <summary>Time slot endpoints.</summary>
[ApiController]
[Route("api/time-slots")]
public sealed class TimeSlotsController : ControllerBase
{
    private readonly ITimeSlotService _timeSlotService;

    public TimeSlotsController(ITimeSlotService timeSlotService)
    {
        _timeSlotService = timeSlotService;
    }

    /// <summary>Lists all time slots, or only those inside a time range when both start and end are given.</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<AvailableSlotDto>>> GetAll([FromQuery] TimeOnly? start, [FromQuery] TimeOnly? end)
        => Ok(start.HasValue && end.HasValue
            ? await _timeSlotService.GetByTimeRangeAsync(start.Value, end.Value)
            : await _timeSlotService.GetAllAsync());

    /// <summary>Gets a time slot.</summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AvailableSlotDto>> GetById(Guid id)
    {
        var slot = await _timeSlotService.GetByIdAsync(id);
        return slot is null ? NotFound() : Ok(slot);
    }
}
