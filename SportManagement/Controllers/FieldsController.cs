using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportManagement.DTOs.Common.Requests;
using SportManagement.DTOs.Fields;
using SportManagement.DTOs.Page;
using SportManagement.Extensions;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

[ApiController]
[Route("api/fields")]
public sealed class FieldsController : ControllerBase
{
    private readonly IFieldService _fieldService;

    public FieldsController(IFieldService fieldService)
    {
        _fieldService = fieldService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResultDto<FieldResponseDto>>> GetActive([FromQuery] string? fieldType, [FromQuery] PaginationParams parameters) => Ok(await _fieldService.GetActiveAsync(parameters, fieldType));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<FieldResponseDto>> GetById(Guid id)
    {
        var field = await _fieldService.GetActiveByIdAsync(id);
        return field is null ? NotFound() : Ok(field);
    }

    [HttpGet("~/api/sport-centers/{sportCenterId:guid}/fields")]
    public async Task<ActionResult<PagedResultDto<FieldResponseDto>>> GetActiveByCenter(Guid sportCenterId, [FromQuery] string? fieldType, [FromQuery] PaginationParams parameters) => Ok(await _fieldService.GetActiveByCenterAsync(sportCenterId, parameters, fieldType));

    [Authorize(Roles = "Owner")]
    [HttpGet("~/api/sport-centers/mine/{sportCenterId:guid}/fields")]
    public async Task<ActionResult<IEnumerable<FieldResponseDto>>> GetByCenterForOwner(Guid sportCenterId) => Ok(await _fieldService.GetByCenterForOwnerAsync(sportCenterId, User.GetUserId()));

    [Authorize(Roles = "Owner")]
    [HttpGet("mine/{id:guid}")]
    public async Task<ActionResult<FieldResponseDto>> GetMineById(Guid id)
    {
        var field = await _fieldService.GetOwnerFieldAsync(id, User.GetUserId());
        return field is null ? NotFound() : Ok(field);
    }

    [Authorize(Roles = "Owner")]
    [HttpPost]
    public async Task<ActionResult<FieldResponseDto>> Create([FromBody] CreateFieldDto request)
    {
        var field = await _fieldService.CreateAsync(User.GetUserId(), request);
        return CreatedAtAction(nameof(GetMineById), new { id = field.Id }, field);
    }

    [Authorize(Roles = "Owner")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<FieldResponseDto>> Update(Guid id, [FromBody] UpdateFieldDto request) => Ok(await _fieldService.UpdateAsync(id, User.GetUserId(), request));

    [Authorize(Roles = "Owner")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        await _fieldService.DeleteAsync(id, User.GetUserId());
        return NoContent();
    }

    [Authorize(Roles = "Owner")]
    [HttpPost("{id:guid}/close")]
    public async Task<ActionResult<FieldClosureResultDto>> Close(Guid id, [FromBody] ReasonRequestDto request) => Ok(await _fieldService.CloseAsync(id, User.GetUserId(), request.Reason));

    [Authorize(Roles = "Owner")]
    [HttpPost("{id:guid}/reactivate")]
    public async Task<IActionResult> Reactivate(Guid id)
    {
        await _fieldService.ReactivateAsync(id, User.GetUserId());
        return NoContent();
    }
}
