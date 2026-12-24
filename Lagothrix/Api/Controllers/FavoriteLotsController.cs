using Api.DTOs.FavoriteLots.Response;
using Api.DTOs.Lot.Response;
using Dal;
using Dal.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers;

[ApiController]
[Route("/api/lots/favorites")]
[Authorize]
public class FavoriteLotsController : Controller
{
    private readonly NpgsqlDbContext _context;
    private readonly UserManager<UserEntity> _userManager;

    public FavoriteLotsController(
        NpgsqlDbContext context,
        UserManager<UserEntity> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    [HttpGet]
    public async Task<IActionResult> GetFavoriteLots()
    {
        var user = await _userManager.GetUserAsync(User);
        var favoriteLots = _context.FavoriteLots
            .Include(lot => lot.Lot)
            .Include(lot => lot.Lot.AiEstimatedValue)
            .Where(lot => lot.UserId == user.Id)
            .Select(lot => LotResponse.FromEntity(lot.Lot));

        return Ok(new LotsListResponse([.. favoriteLots]));
    }

    [HttpPost]
    [Route("{lotId:guid}")]
    public async Task<IActionResult> AddLotToFavorites(
        [FromRoute] Guid lotId,
        CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);
        var lotExists = await _context.Lots.AnyAsync(lot => lot.Id == lotId
        && lot.Status == Dal.Entities.Lot.LotStatus.Active, cancellationToken);
        if (!lotExists) return NotFound(new { lotId });

        var favLot = await _context.FavoriteLots.FindAsync([lotId, user.Id], cancellationToken);
        if (favLot != null)
            return Ok(new FavoriteLotResponse(favLot.UserId, favLot.LotId, favLot.AddedAt));

        favLot = new()
        {
            LotId = lotId,
            UserId = user.Id,
            User = user,
            AddedAt = DateTime.UtcNow,
        };
        await _context.FavoriteLots.AddAsync(favLot, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        return Ok(new FavoriteLotResponse(favLot.UserId, favLot.LotId, favLot.AddedAt));
    }

    [HttpDelete]
    [Route("{lotId:guid}")]
    public async Task<IActionResult> RemoveLotFromFavorites(
        [FromRoute] Guid lotId,
        CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);
        var lotExists = await _context.Lots.AnyAsync(lot => lot.Id == lotId
        && lot.Status == Dal.Entities.Lot.LotStatus.Active, cancellationToken);
        if (!lotExists) return NotFound(new { lotId });

        var favLot = await _context.FavoriteLots.FindAsync([lotId, user.Id], cancellationToken);
        if (favLot == null)
            return NoContent();
        _context.FavoriteLots.Remove(favLot);
        await _context.SaveChangesAsync(cancellationToken);

        return Ok(new FavoriteLotResponse(favLot.UserId, favLot.LotId, favLot.AddedAt));
    }
}
