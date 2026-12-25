using Api.DTOs.Offer;
using Api.DTOs.Offer.Response;
using Dal;
using Dal.Entities;
using Dal.Entities.ExchangeOffer;
using FluentResults;
using Infrastructure;
using Logic.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers;

[ApiController]
[AuthorizeLotManagement]
[Route("/api/exchange-offers")]
public class ExchangeOffersController : Controller
{
    private readonly NpgsqlDbContext _context;
    private readonly UserManager<UserEntity> _userManager;
    private readonly IAuthorizationService _authorizationService;

    public ExchangeOffersController(
        NpgsqlDbContext context,
        UserManager<UserEntity> userManager,
        IAuthorizationService authorizationService)
    {
        _context = context;
        _userManager = userManager;
        _authorizationService = authorizationService;
    }

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> CreateNewOffer(
        [FromBody] OfferCreateRequest request,
        CancellationToken cancellationToken)
    {
        var offerLot = await _context.Lots.FindAsync([request.OfferLotId], cancellationToken);
        if (offerLot == null) return NotFound(new { request.OfferLotId });
        if (offerLot.Status != Dal.Entities.Lot.LotStatus.Active)
            return BadRequest(new { offerLot.Id, offerLot.Status });

        var authorizationResult = await _authorizationService.AuthorizeAsync(
            User,
            offerLot,
            new IsLotOwnerRequirement(string.Empty));
        if (!authorizationResult.Succeeded) return Forbid();

        var targetLot = await _context.Lots.FindAsync([request.TargetLotId], cancellationToken);
        if (targetLot == null) return NotFound(request.TargetLotId);

        ExchangeOfferEntity offer = new()
        {
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            Id = Guid.NewGuid(),
            OfferLotId = request.OfferLotId,
            TargetLotId = request.TargetLotId,
            ReceiverId = targetLot!.UserId,
            SenderId = offerLot!.UserId,
            Status = OfferStatus.Pending,
        };
        var offerEntity = (await _context.ExchangeOffers.AddAsync(offer, cancellationToken)).Entity;
        await _context.SaveChangesAsync(cancellationToken);

        return Ok(OfferResponse.FromEntity(offerEntity));
    }

    [HttpGet]
    [Route("incoming")]
    public async Task<IActionResult> GetIncomingOffersAsync()
    {
        var userTask = _userManager.GetUserAsync(User);
        if (await userTask is not UserEntity user) return NotFound("No user found");
        IReadOnlyCollection<OfferResponse> offers = [.._context.ExchangeOffers
            .Where(o => o.ReceiverId == user.Id && o.Status == OfferStatus.Pending)
            .Select(OfferResponse.FromEntity)];

        return offers.Count != 0 ? Ok(new OffersResponseList(offers)) : NoContent();
    }

    [HttpGet]
    [Route("outgoing")]
    public async Task<IActionResult> GetOutgoingOffersAsync()
    {
        var userTask = _userManager.GetUserAsync(User);
        if (await userTask is not UserEntity user) return NotFound("No user found");
        IReadOnlyCollection<OfferResponse> offers = [.._context.ExchangeOffers
            .Where(o => o.SenderId == user.Id && o.Status == OfferStatus.Pending)
            .Select(OfferResponse.FromEntity)];

        return offers.Count != 0 ? Ok(new OffersResponseList(offers)) : NoContent();
    }

    [HttpGet]
    [Route("{id:guid}")]
    public async Task<IActionResult> GetOfferAsync(
        [FromRoute] Guid id)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null)
            return NotFound(new { UserId = id });
        var offer = _context.ExchangeOffers.SingleOrDefault(o =>
            (o.ReceiverId == user.Id || o.SenderId == user.Id) && o.Id == id);
        if (offer == null)
            return NotFound(new { OfferId = id });
        return Ok(OfferResponse.FromEntity(offer));
    }

    private async Task<Result<ExchangeOfferEntity>> SetOfferStatusAsync(Guid id, OfferStatus status)
    {
        var tryResult = await Result
            .Try(async Task<UserEntity?> () => await _userManager.GetUserAsync(User));
        return tryResult
            .Bind(user => _context.ExchangeOffers.Single(o => o.ReceiverId == user!.Id && o.Id == id))
            .Bind(offer =>
            {
                offer.Status = status;
                offer.UpdatedAt = DateTime.UtcNow;
                return Result.Ok(offer);
            });
    }

    private IActionResult GetOfferUpdateResult(Result<ExchangeOfferEntity> offerResult)
    {
        return offerResult switch
        {
            { IsSuccess: true } => Ok(OfferResponse.FromEntity(offerResult.Value)),

            var r when r.Errors.Contains(new Error("User not found"))
                => BadRequest(offerResult.Errors),

            _ => NotFound(offerResult.Errors)
        };
    }

    [HttpPost]
    [Route("{id:guid}/accept")]
    [Authorize]
    public async Task<IActionResult> AcceptOfferAsync(
        [FromRoute] Guid id,
        CancellationToken cancellationToken)
    {
        var offer = await _context.ExchangeOffers
            .Include(offer => offer.TargetLot)
            .FirstOrDefaultAsync(offer => offer.Id == id, cancellationToken);
        if (offer == null) return NotFound(new { OfferId = id });
        if (offer.Status != OfferStatus.Pending) return BadRequest(new {OfferId = id, offer.Status});
        var user = await _userManager.GetUserAsync(User);
        if (offer.TargetLot.UserId != user.Id) return NotFound(new { OfferId = id });

        var changedOffer = await SetOfferStatusAsync(id, OfferStatus.Approved);
        await _context.SaveChangesAsync(cancellationToken);
        return GetOfferUpdateResult(changedOffer);
    }

    [HttpPost]
    [Route("{id:guid}/reject")]
    [Authorize]
    public async Task<IActionResult> RejectOfferAsync(
        [FromRoute] Guid id,
        CancellationToken cancellationToken)
    {
        var offer = await _context.ExchangeOffers
            .Include(offer => offer.TargetLot)
            .FirstOrDefaultAsync(offer => offer.Id == id, cancellationToken);
        if (offer == null) return NotFound(new { OfferId = id });
        if (offer.Status != OfferStatus.Pending) return BadRequest(new { OfferId = id, offer.Status });
        var user = await _userManager.GetUserAsync(User);
        if (offer.TargetLot.UserId != user.Id) return NotFound(new { OfferId = id });

        var changedOffer = await SetOfferStatusAsync(id, OfferStatus.Denied);
        await _context.SaveChangesAsync(cancellationToken);
        return GetOfferUpdateResult(changedOffer);
    }
}
