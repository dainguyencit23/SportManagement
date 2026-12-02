using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportManagement.DTOs.Favorites;
using SportManagement.Extensions;
using SportManagement.Services.Interfaces;

namespace SportManagement.Controllers;

// ADDED: The signed-in player's favorite sport centers.
/// <summary>Favorite endpoints.</summary>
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

    /// <summary>Lists the signed-in user's favorite sport centers.</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<FavoriteResponseDto>>> GetMine()
        => Ok(await _favoriteService.GetByUserAsync(User.GetUserId()));

    /// <summary>Tells whether a sport center is in the signed-in user's favorites.</summary>
    [HttpGet("check/{sportCenterId:guid}")]
    public async Task<IActionResult> IsFavorite(Guid sportCenterId)
        => Ok(new { isFavorite = await _favoriteService.IsFavoriteAsync(User.GetUserId(), sportCenterId) });

    /// <summary>Adds a sport center to the signed-in user's favorites.</summary>
    [HttpPost("{sportCenterId:guid}")]
    public async Task<ActionResult<FavoriteResponseDto>> Add(Guid sportCenterId)
        => Ok(await _favoriteService.AddAsync(User.GetUserId(), sportCenterId));

    /// <summary>Removes a favorite by its favorite id.</summary>
    [HttpDelete("{favoriteId:guid}")]
    public async Task<IActionResult> Remove(Guid favoriteId)
    {
        await _favoriteService.RemoveAsync(User.GetUserId(), favoriteId);
        return NoContent();
    }
}
