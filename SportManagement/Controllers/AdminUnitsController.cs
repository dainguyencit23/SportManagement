using Microsoft.AspNetCore.Mvc;
using SportManagement.DTOs.AdminUnits;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

[ApiController]
[Route("api/provinces")]
public sealed class AdminUnitsController : ControllerBase
{
    private readonly IAdminUnitService _adminUnitService;

    public AdminUnitsController(IAdminUnitService adminUnitService) => _adminUnitService = adminUnitService;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ProvinceDto>>> GetProvinces()
        => Ok(await _adminUnitService.GetProvincesAsync());

    [HttpGet("{code}/wards")]
    public async Task<ActionResult<IReadOnlyList<WardDto>>> GetWards(string code)
        => Ok(await _adminUnitService.GetWardsAsync(code));
}
