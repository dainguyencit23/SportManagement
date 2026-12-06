using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportManagement.DTOs.Favorites;
using SportManagement.Extensions;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

[ApiController]
[Route("api/favorites")]
[Authorize]
public sealed class FavoritesController : ControllerBase
{
    private readonly IFavoriteService _favoriteService;

    public FavoritesController(IFavoriteService favoriteService)
    {
        _favoriteService = favoriteService;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<FavoriteResponseDto>>> GetMine() => Ok(await _favoriteService.GetByUserAsync(User.GetUserId()));

    [HttpGet("sport-centers/{sportCenterId:guid}")]
    public async Task<IActionResult> IsFavorite(Guid sportCenterId) => Ok(new { isFavorite = await _favoriteService.IsFavoriteAsync(User.GetUserId(), sportCenterId) });

    [HttpPost("sport-centers/{sportCenterId:guid}")]
    public async Task<ActionResult<FavoriteResponseDto>> Add(Guid sportCenterId) => Ok(await _favoriteService.AddAsync(User.GetUserId(), sportCenterId));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Remove(Guid id)
    {
        await _favoriteService.RemoveAsync(User.GetUserId(), id);
        return NoContent();
    }
}
