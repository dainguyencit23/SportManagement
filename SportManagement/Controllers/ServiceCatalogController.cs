using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportManagement.DTOs.Page;
using SportManagement.DTOs.Services;
using SportManagement.Extensions;
using SportManagement.Models;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

// ADDED: Extra services (drinks, equipment rental...) that players add to bookings; managed by administrators.
/// <summary>Service catalog endpoints.</summary>
[ApiController]
[Route("api/services")]
public sealed class ServiceCatalogController : ControllerBase
{
    private readonly IServiceCatalogService _serviceCatalogService;

    public ServiceCatalogController(IServiceCatalogService serviceCatalogService)
    {
        _serviceCatalogService = serviceCatalogService;
    }

    /// <summary>Lists Active services.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResultDto<ServiceResponseDto>>> GetActive([FromQuery] PaginationParams parameters)
        => Ok(await _serviceCatalogService.GetActiveAsync(parameters));

    /// <summary>Gets a service.</summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ServiceResponseDto>> GetById(Guid id)
    {
        var service = await _serviceCatalogService.GetByIdAsync(id);
        return service is null ? NotFound() : Ok(service);
    }

    // admin

    // RULE: GetListAsync takes no admin id, so the role check lives on the endpoint.
    /// <summary>Lists services of any status, filtered by status and keyword (Admin).</summary>
    [Authorize(Roles = "Admin")]
    [HttpGet("admin")]
    public async Task<ActionResult<IEnumerable<ServiceResponseDto>>> GetList([FromQuery] ServiceStatus? status, [FromQuery] string? keyword)
        => Ok(await _serviceCatalogService.GetListAsync(status, keyword));

    /// <summary>Creates a service (Admin).</summary>
    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<ServiceResponseDto>> Create([FromBody] CreateServiceDto request)
    {
        var service = await _serviceCatalogService.CreateAsync(User.GetUserId(), request);
        return CreatedAtAction(nameof(GetById), new { id = service.Id }, service);
    }

    /// <summary>Updates a service (Admin).</summary>
    [Authorize(Roles = "Admin")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ServiceResponseDto>> Update(Guid id, [FromBody] UpdateServiceDto request)
        => Ok(await _serviceCatalogService.UpdateAsync(id, User.GetUserId(), request));

    /// <summary>Activates a service (Admin).</summary>
    [Authorize(Roles = "Admin")]
    [HttpPost("{id:guid}/activate")]
    public async Task<IActionResult> Activate(Guid id)
    {
        await _serviceCatalogService.ActivateAsync(id, User.GetUserId());
        return NoContent();
    }

    /// <summary>Deactivates a service (Admin).</summary>
    [Authorize(Roles = "Admin")]
    [HttpPost("{id:guid}/deactivate")]
    public async Task<IActionResult> Deactivate(Guid id)
    {
        await _serviceCatalogService.DeactivateAsync(id, User.GetUserId());
        return NoContent();
    }

    /// <summary>Deletes a service, or deactivates it when bookings already use it (Admin).</summary>
    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
        => Ok(new { result = (await _serviceCatalogService.DeleteAsync(id, User.GetUserId())).ToString() });
}
