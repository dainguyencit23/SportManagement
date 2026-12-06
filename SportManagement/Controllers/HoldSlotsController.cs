using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportManagement.DTOs.HoldSlots.Requests;
using SportManagement.DTOs.HoldSlots.Responses;
using SportManagement.Extensions;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

[ApiController]
[Route("api/hold-slots")]
[Authorize]
public sealed class HoldSlotsController : ControllerBase
{
    private readonly IHoldSlotService _holdSlotService;

    public HoldSlotsController(IHoldSlotService holdSlotService)
    {
        _holdSlotService = holdSlotService;
    }

    [HttpPost]
    public async Task<ActionResult<HoldSlotResponseDto>> Create([FromBody] HoldSlotRequestDto request)
        => Ok(await _holdSlotService.CreateAsync(User.GetUserId(), request));

    [HttpGet("mine")]
    public async Task<ActionResult<IEnumerable<HoldSlotResponseDto>>> GetMine()
        => Ok(await _holdSlotService.GetActiveByUserAsync(User.GetUserId()));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Release(Guid id)
    {
        await _holdSlotService.ReleaseAsync(id, User.GetUserId());
        return NoContent();
    }
}
