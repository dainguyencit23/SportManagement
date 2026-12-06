using Microsoft.AspNetCore.Mvc;
using SportManagement.DTOs.Availability.Responses;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

[ApiController]
[Route("api/time-slots")]
public sealed class TimeSlotsController : ControllerBase
{
    private readonly ITimeSlotService _timeSlotService;

    public TimeSlotsController(ITimeSlotService timeSlotService)
    {
        _timeSlotService = timeSlotService;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<AvailableSlotDto>>> GetAll([FromQuery] TimeOnly? start, [FromQuery] TimeOnly? end)
    {
        if (start is null && end is null)
            return Ok(await _timeSlotService.GetAllAsync());
        if (start is null || end is null)
            return BadRequest(new { message = "Both start and end are required to filter by time range." });
        return Ok(await _timeSlotService.GetByTimeRangeAsync(start.Value, end.Value));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AvailableSlotDto>> GetById(Guid id)
    {
        var slot = await _timeSlotService.GetByIdAsync(id);
        return slot is null ? NotFound() : Ok(slot);
    }
}
