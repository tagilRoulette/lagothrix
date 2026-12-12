using Api.DTOs.Offer;
using Dal;
using Dal.Entities;
using Dal.Entities.ExchangeOffer;
using FluentResults;
using Infrastructure;
using Logic.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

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
        [FromBody] CreateRequest request,
        CancellationToken cancellationToken
        )
    {
        var offerLot = await _context.Lots.FindAsync([request.OfferLotId], cancellationToken);
        if (offerLot == null) return NotFound(request.OfferLotId);

        var authorizationResult = await _authorizationService.AuthorizeAsync(
            User,
            offerLot.UserId,
            new IsLotOwnerRequirement(string.Empty));
        if (!authorizationResult.Succeeded) return Unauthorized();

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

        CreateExchangeResponse response = new(
            offerEntity.Id,
            offerEntity.Status,
            offerEntity.CreatedAt,
            offerEntity.UpdatedAt,
            offerEntity.OfferLotId,
            offerEntity.TargetLotId,
            offerEntity.SenderId,
            offerEntity.ReceiverId
            );
        return Ok(response);
    }

    [HttpGet]
    [Route("incoming")]
    [Authorize]
    public async Task<IActionResult> GetIncomingOffersAsync()
    {
        var userTask = _userManager.GetUserAsync(User);
        if (await userTask is not UserEntity user) return NotFound("No user found");
        var offers = _context.ExchangeOffers.Where(o => o.ReceiverId == user.Id);

        return offers.Any() ? Ok(offers) : NoContent();
    }

    [HttpGet]
    [Route("outgoing")]
    [Authorize]
    public async Task<IActionResult> GetOutgoingOffersAsync()
    {
        var userTask = _userManager.GetUserAsync(User);
        if (await userTask is not UserEntity user) return NotFound("No user found");
        var offers = _context.ExchangeOffers.Where(o => o.SenderId == user.Id);

        return offers.Any() ? Ok(offers) : NoContent();
    }

    [HttpGet]
    [Route("{id:guid}")]
    public async Task<IActionResult> GetOfferAsync(
        [FromRoute] Guid id
        )
    {
        var userTask = _userManager.GetUserAsync(User);
        if (await userTask is not UserEntity user) return NotFound("No user found");
        var offerTryGet = Result.Try(() =>
        _context.ExchangeOffers.Single(o => o.SenderId == user.Id && o.Id == id));
        return offerTryGet.IsSuccess ? Ok(offerTryGet.Value) : NotFound(offerTryGet.Errors);
    }

    private async Task<Result<ExchangeOfferEntity>> SetOfferStatusAsync(Guid id, OfferStatus status)
    {
        var tryResult = await Result
            .Try(async Task<UserEntity?> () => await _userManager.GetUserAsync(User));
        return tryResult
            .Bind(user =>
            {
                return user != null
                ? Result.Ok(user)
                : Result.Fail("User not found");
            })
            .Bind(user => _context.ExchangeOffers.Single(o => o.SenderId == user.Id && o.Id == id))
            .Bind(offer =>
            {
                offer.Status = status;
                offer.UpdatedAt = DateTime.UtcNow;
                return Result.Try(() => _context.ExchangeOffers.Update(offer).Entity);
            });
    }

    private IActionResult GetOfferUpdateResult(Result<ExchangeOfferEntity> offerResult)
    {
        return offerResult switch
        {
            { IsSuccess: true } => Ok(offerResult.Value),

            var r when r.Errors.Contains(new Error("User not found"))
                => BadRequest(offerResult.Errors),

            _ => NotFound(offerResult.Errors)
        };
    }

    [HttpPost]
    [Route("{id:guid}/accept")]
    public async Task<IActionResult> AcceptOffer(
        [FromRoute] Guid id,
        CancellationToken cancellationToken
        )
    {
        var changedOffer = await SetOfferStatusAsync(id, OfferStatus.Approved);
        await _context.SaveChangesAsync(cancellationToken);
        return GetOfferUpdateResult(changedOffer);
    }

    [HttpPost]
    [Route("{id:guid}/reject")]
    public async Task<IActionResult> RejectOfferAsync(
        [FromRoute] Guid id,
        CancellationToken cancellationToken
        )
    {
        var changedOffer = await SetOfferStatusAsync(id, OfferStatus.Denied);
        await _context.SaveChangesAsync(cancellationToken);
        return GetOfferUpdateResult(changedOffer);
    }
}
