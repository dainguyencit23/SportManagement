using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportManagement.DTOs.HoldSlots.Requests;
using SportManagement.DTOs.HoldSlots.Responses;
using SportManagement.Extensions;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

// ADDED: Temporary slot holds while the player fills in the booking form.
/// <summary>Slot hold endpoints for the signed-in player.</summary>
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

    /// <summary>Holds slots of a field on a date for a few minutes.</summary>
    [HttpPost]
    public async Task<ActionResult<HoldSlotResponseDto>> Create([FromBody] HoldSlotRequestDto request)
        => Ok(await _holdSlotService.CreateAsync(User.GetUserId(), request));

    /// <summary>Lists the signed-in player's active holds.</summary>
    [HttpGet("mine")]
    public async Task<ActionResult<IEnumerable<HoldSlotResponseDto>>> GetMine()
        => Ok(await _holdSlotService.GetActiveByUserAsync(User.GetUserId()));

    /// <summary>Releases one of the signed-in player's holds.</summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Release(Guid id)
    {
        await _holdSlotService.ReleaseAsync(id, User.GetUserId());
        return NoContent();
    }
}
