using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportManagement.DTOs.Page;
using SportManagement.DTOs.Services;
using SportManagement.Extensions;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

[ApiController]
[Route("api/services")]
public sealed class ServicesController : ControllerBase
{
    private readonly IServiceCatalogService _serviceCatalogService;

    public ServicesController(IServiceCatalogService serviceCatalogService)
    {
        _serviceCatalogService = serviceCatalogService;
    }


    [HttpGet]
    public async Task<ActionResult<PagedResultDto<ServiceResponseDto>>> GetActive([FromQuery] Guid? sportCenterId, [FromQuery] PaginationParams parameters) => Ok(await _serviceCatalogService.GetActiveAsync(parameters, sportCenterId));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ServiceResponseDto>> GetById(Guid id)
    {
        var service = await _serviceCatalogService.GetByIdAsync(id);
        return service is null ? NotFound() : Ok(service);
    }

    [HttpGet("~/api/fields/{fieldId:guid}/services")]
    public async Task<ActionResult<IEnumerable<ServiceResponseDto>>> GetActiveForField(Guid fieldId) => Ok(await _serviceCatalogService.GetActiveForFieldAsync(fieldId));

    [Authorize(Roles = "Owner")]
    [HttpGet("~/api/sport-centers/mine/{sportCenterId:guid}/services")]
    public async Task<ActionResult<IEnumerable<ServiceResponseDto>>> GetByCenterForOwner(Guid sportCenterId) => Ok(await _serviceCatalogService.GetByCenterForOwnerAsync(sportCenterId, User.GetUserId()));

    [Authorize(Roles = "Owner")]
    [HttpPost]
    public async Task<ActionResult<ServiceResponseDto>> Create([FromBody] CreateServiceDto request)
    {
        var service = await _serviceCatalogService.CreateAsync(User.GetUserId(), request);
        return CreatedAtAction(nameof(GetById), new { id = service.Id }, service);
    }

    [Authorize(Roles = "Owner")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ServiceResponseDto>> Update(Guid id, [FromBody] UpdateServiceDto request) => Ok(await _serviceCatalogService.UpdateAsync(id, User.GetUserId(), request));

    [Authorize(Roles = "Owner")]
    [HttpPut("{id:guid}/status")]
    public async Task<ActionResult<ServiceResponseDto>> SetStatus(Guid id, [FromBody] SetServiceStatusDto request) => Ok(await _serviceCatalogService.SetStatusAsync(id, User.GetUserId(), request.Status!.Value));

    [Authorize(Roles = "Owner")]
    [HttpPost("{id:guid}/activate")]
    public async Task<IActionResult> Activate(Guid id)
    {
        await _serviceCatalogService.ActivateAsync(id, User.GetUserId());
        return NoContent();
    }

    [Authorize(Roles = "Owner")]
    [HttpPost("{id:guid}/deactivate")]
    public async Task<IActionResult> Deactivate(Guid id)
    {
        await _serviceCatalogService.DeactivateAsync(id, User.GetUserId());
        return NoContent();
    }

    [Authorize(Roles = "Owner")]
    [HttpGet("{id:guid}/in-use")]
    public async Task<IActionResult> IsUsedByBooking(Guid id) => Ok(new { inUse = await _serviceCatalogService.IsUsedByBookingAsync(id) });

    [Authorize(Roles = "Owner")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var result = await _serviceCatalogService.DeleteAsync(id, User.GetUserId());
        return Ok(new { result = result.ToString() });
    }

    [Authorize(Roles = "Owner")]
    [HttpPut("~/api/fields/{fieldId:guid}/services")]
    public async Task<ActionResult<IEnumerable<ServiceResponseDto>>> SetFieldServices(Guid fieldId, [FromBody] SetFieldServicesDto request) => Ok(await _serviceCatalogService.SetFieldServicesAsync(fieldId, User.GetUserId(), request.ServiceIds));
}
