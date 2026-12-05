using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportManagement.DTOs.Page;
using SportManagement.DTOs.Services;
using SportManagement.Extensions;
using SportManagement.Models;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

// ADDED: Extra services (drinks, equipment rental...) that players add to bookings.
// RULE: Each service belongs to one sport center; its owner manages it and links it to the center's fields.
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

    /// <summary>Lists Active services, optionally of one sport center.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResultDto<ServiceResponseDto>>> GetActive([FromQuery] Guid? sportCenterId, [FromQuery] PaginationParams parameters)
        => Ok(await _serviceCatalogService.GetActiveAsync(parameters, sportCenterId));

    /// <summary>Gets a service.</summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ServiceResponseDto>> GetById(Guid id)
    {
        var service = await _serviceCatalogService.GetByIdAsync(id);
        return service is null ? NotFound() : Ok(service);
    }

    /// <summary>Lists the Active services a field offers (shown when booking that field).</summary>
    [HttpGet("~/api/fields/{fieldId:guid}/services")]
    public async Task<ActionResult<IEnumerable<ServiceResponseDto>>> GetForField(Guid fieldId)
        => Ok(await _serviceCatalogService.GetActiveForFieldAsync(fieldId));

    // owner

    /// <summary>Lists the services of one of the owner's sport centers, any status, with their linked fields.</summary>
    [Authorize(Roles = "Owner")]
    [HttpGet("mine")]
    public async Task<ActionResult<IEnumerable<ServiceResponseDto>>> GetMine([FromQuery, Required] Guid? sportCenterId)
        => Ok(await _serviceCatalogService.GetByCenterForOwnerAsync(sportCenterId!.Value, User.GetUserId()));

    /// <summary>Creates a service in one of the owner's sport centers, optionally linked to some of its fields.</summary>
    [Authorize(Roles = "Owner")]
    [HttpPost]
    public async Task<ActionResult<ServiceResponseDto>> Create([FromBody] CreateServiceDto request)
    {
        var service = await _serviceCatalogService.CreateAsync(User.GetUserId(), request);
        return CreatedAtAction(nameof(GetById), new { id = service.Id }, service);
    }

    /// <summary>Updates a service; fieldIds (when sent) replaces the fields that offer it.</summary>
    [Authorize(Roles = "Owner")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ServiceResponseDto>> Update(Guid id, [FromBody] UpdateServiceDto request)
        => Ok(await _serviceCatalogService.UpdateAsync(id, User.GetUserId(), request));

    /// <summary>Activates a service.</summary>
    [Authorize(Roles = "Owner")]
    [HttpPost("{id:guid}/activate")]
    public async Task<IActionResult> Activate(Guid id)
    {
        await _serviceCatalogService.ActivateAsync(id, User.GetUserId());
        return NoContent();
    }

    /// <summary>Deactivates a service.</summary>
    [Authorize(Roles = "Owner")]
    [HttpPost("{id:guid}/deactivate")]
    public async Task<IActionResult> Deactivate(Guid id)
    {
        await _serviceCatalogService.DeactivateAsync(id, User.GetUserId());
        return NoContent();
    }

    /// <summary>Deletes a service, or deactivates it when bookings already use it.</summary>
    [Authorize(Roles = "Owner")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
        => Ok(new { result = (await _serviceCatalogService.DeleteAsync(id, User.GetUserId())).ToString() });

    /// <summary>Replaces the services one of the owner's fields offers (services of the field's center only).</summary>
    [Authorize(Roles = "Owner")]
    [HttpPut("~/api/fields/{fieldId:guid}/services")]
    public async Task<ActionResult<IEnumerable<ServiceResponseDto>>> SetForField(Guid fieldId, [FromBody] SetFieldServicesDto request)
        => Ok(await _serviceCatalogService.SetFieldServicesAsync(fieldId, User.GetUserId(), request.ServiceIds));

    // admin

    // RULE: Admins only view services; owners manage them.
    /// <summary>Lists services of every center and status, filtered by status, center and keyword (Admin, read-only).</summary>
    [Authorize(Roles = "Admin")]
    [HttpGet("admin")]
    public async Task<ActionResult<IEnumerable<ServiceResponseDto>>> GetList([FromQuery] ServiceStatus? status, [FromQuery] Guid? sportCenterId, [FromQuery] string? keyword)
        => Ok(await _serviceCatalogService.GetListAsync(status, keyword, sportCenterId));
}
