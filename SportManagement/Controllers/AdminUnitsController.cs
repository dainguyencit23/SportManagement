using Microsoft.AspNetCore.Mvc;
using SportManagement.DTOs.AdminUnits;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

/// <summary>Public, read-only Vietnamese provinces and wards for address pickers.</summary>
[ApiController]
[Route("api/provinces")]
public sealed class AdminUnitsController : ControllerBase
{
    private readonly IAdminUnitService _adminUnitService;

    public AdminUnitsController(IAdminUnitService adminUnitService) => _adminUnitService = adminUnitService;

    /// <summary>Lists the 34 provinces and centrally-governed cities.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ProvinceDto>>> GetProvinces()
        => Ok(await _adminUnitService.GetProvincesAsync());

    /// <summary>Lists the wards, communes and special zones of one province.</summary>
    [HttpGet("{code}/wards")]
    public async Task<ActionResult<IReadOnlyList<WardDto>>> GetWards(string code)
        => Ok(await _adminUnitService.GetWardsAsync(code));
}
