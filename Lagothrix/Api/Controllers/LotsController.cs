using System.Linq.Expressions;
using System.Reflection;
using Api.DTOs.AiEstimation;
using Api.DTOs.Lot.Request;
using Api.DTOs.Lot.Response;
using Dal;
using Dal.Entities;
using Dal.Entities.Lot;
using Logic;
using Logic.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers;

[ApiController]
[Route("/api/lots")]
public class LotsController : Controller
{
    private readonly NpgsqlDbContext _context;
    private readonly IAiAssistantService _assistantService;
    private readonly UserManager<UserEntity> _userManager;

    public LotsController(
        NpgsqlDbContext context,
        IAiAssistantService assistantService,
        UserManager<UserEntity> userManager)
    {
        _context = context;
        _assistantService = assistantService;
        _userManager = userManager;
    }

    [HttpGet]
    [Route("{id:guid}/estimate")]
    public async Task<IActionResult> GetLastLotAiEstimatedValue(
        [FromRoute] Guid id,
        CancellationToken cancellationToken)
    {
        var lot = await _context.Lots
            .Include(x => x.AiEstimatedValue)
            .FirstOrDefaultAsync(lot => lot.Id == id, cancellationToken);
        var user = await _userManager.GetUserAsync(User);
        if (lot == null || lot.Status != LotStatus.Active && (user == null || user.Id != lot.UserId))
            return NotFound(new { LotId = id });
        AiEstimatedValueEntity aiEstimatedValue = lot.AiEstimatedValue;
        AiEstimationResponse response = new(aiEstimatedValue.EstimatedValue, aiEstimatedValue.Id, aiEstimatedValue.CreatedAt);
        return Ok(response);
    }

    [HttpGet]
    public async Task<IActionResult> GetAllAsync(
        [FromQuery] GetAllLotsRequest request,
        CancellationToken cancellationToken)
    {
        IReadOnlyCollection<LotResponse> lotsCollection = [..await Task.Run(() =>
            GetLotsWithAppliedRequestParameters(request, _context)
            .Where(lot => lot.Status == LotStatus.Active)
            .Select(LotResponse.FromEntity), cancellationToken)];
        return Ok(new LotsListResponse(lotsCollection));
    }

    private static IEnumerable<LotEntity> GetLotsWithAppliedRequestParameters(
        GetAllLotsRequest request,
        NpgsqlDbContext context)
    {
        IEnumerable<LotEntity> lots = context.Lots
            .Include(lot => lot.Category)
            .Include(lot => lot.AiEstimatedValue)
            .Include(lot => lot.Images);
        if (request.CategoryId != null)
            lots = lots.Where(lot => lot.CategoryId == request.CategoryId);
        if (request.LotType != null)
            lots = lots.Where(lot => lot.Type == request.LotType);
        if (request.SearchQuery != null)
            lots = lots.Where(lot => lot.Title.Contains(request.SearchQuery));
        if (request.EstimatedValueFork != null)
            lots = lots.Where(lot =>
            request.EstimatedValueFork.Value.LowerLimit <= lot.EstimatedValue
            && lot.EstimatedValue <= request.EstimatedValueFork.Value.UpperLimit);
        return OrderLots(request, lots);
    }

    private static IEnumerable<LotEntity> OrderLots(GetAllLotsRequest request, IEnumerable<LotEntity> lots)
    {
        Func<LotEntity, object> orderLambda;
        switch (request.SortByFieldName)
        {
            case nameof(LotEntity.Category):
                orderLambda = lot => lot.Category.Name;
                break;
            case nameof(LotEntity.AiEstimatedValue):
                orderLambda = lot => lot.AiEstimatedValue.EstimatedValue;
                break;
            case nameof(LotEntity.Images):
                orderLambda = lot => lot.Images.Count;
                break;
            default:
                orderLambda = null;
                break;
        }
        if (orderLambda != null)
            return request.IsSortAscending
                ? lots.OrderBy(orderLambda)
                : lots.OrderByDescending(orderLambda);
        MethodCallExpression orderByCall = GetOrderByExpression(
            request.SortByFieldName,
            lots,
            request.IsSortAscending);
        return (IEnumerable<LotEntity>)Expression.Lambda(orderByCall)
            .Compile()
            .DynamicInvoke();
    }

    private static MethodCallExpression GetOrderByExpression(string propertyName, IEnumerable<LotEntity> lots, bool isAscending)
    {
        var lotType = typeof(LotEntity);
        var prop = lotType.GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public);
        var lotVariable = Expression.Variable(lotType);
        var propertyAccessor = Expression.Property(lotVariable, propertyName);
        var sortablePropSelector = Expression.Lambda(propertyAccessor, lotVariable);

        var orderMethodName = isAscending ? nameof(Enumerable.OrderBy) : nameof(Enumerable.OrderByDescending);
        var orderBy = typeof(Enumerable)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == orderMethodName && m.GetParameters().Length == 2)
            .MakeGenericMethod(lotType, prop.PropertyType);
        var call = Expression.Call(
            orderBy,
            Expression.Constant(lots, typeof(IEnumerable<LotEntity>)),
            sortablePropSelector);

        return call;
    }

    [HttpGet]
    [Route("{id:guid}")]
    public async Task<IActionResult> GetByIdAsync(
        [FromRoute] Guid id,
        CancellationToken cancellationToken
        )
    {
        var user = await _userManager.GetUserAsync(User);
        LotEntity? lot = await _context.Lots
            .Include(lot => lot.AiEstimatedValue)
            .FirstOrDefaultAsync(lot => lot.Id == id, cancellationToken);
        if (lot == null || lot.Status != LotStatus.Active && (user == null || user.Id != lot.UserId))
            return NotFound(new { LotId = id });
        return Ok(LotResponse.FromEntity(lot));
    }

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> CreateLotAsync(
        [FromBody] CreateLotRequest request,
        CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);

        LotEntity lot = new()
        {
            UserId = user.Id,
            Title = request.Title,
            Description = request.Description,
            CategoryId = request.CategoryId,
            Type = request.LotType,
            EstimatedValue = request.EstimatedValue,
            DesiredExchange = request.DesiredExchange,

            Id = Guid.NewGuid(),
            CreatedAt = DateTime.UtcNow,
            Status = LotStatus.Draft,
        };

        var category = await _context.Categories.FindAsync([request.CategoryId], cancellationToken);
        if (category == null) return NotFound(new { request.CategoryId });
        var categoryName = category.Name;
        var aiEstimatedValue = await _assistantService.GetPriceRecommendationAsync(
            new EstimationRequest(
                request.Title,
                request.Description,
                request.LotType.ToString(format: null),
                categoryName
            ), cancellationToken);
        AiEstimatedValueEntity estimatedValueEntity = new()
        {
            Id = Guid.NewGuid(),
            CreatedAt = DateTime.UtcNow,
            EstimatedValue = aiEstimatedValue,
            LotId = lot.Id,
            Lot = lot
        };

        lot.AiEstimatedValue = estimatedValueEntity;
        _context.AiEstimates.Add(estimatedValueEntity);
        _context.Lots.Add(lot);
        await _context.SaveChangesAsync(cancellationToken);

        return Ok(LotResponse.FromEntity(lot));
    }

    [HttpPut]
    [Route("{id:guid}")]
    [AuthorizeLotManagement("id")]
    public async Task<IActionResult> ChangeLotByIdAsync(
        [FromRoute] Guid id,
        [FromBody] ChangeLotRequest request,
        CancellationToken cancellationToken
        )
    {
        var lot = _context.Lots
            .Include(lot => lot.AiEstimatedValue)
            .FirstOrDefault(lot => lot.Id == id);
        if (lot == null) return NotFound(new { LotId = id });

        var targetCategoryId = request.CategoryId ?? lot.CategoryId;
        var categoryName = (await _context.Categories.FindAsync([targetCategoryId], cancellationToken))?.Name;
        if (categoryName == null)
        {
            if (request.CategoryId.HasValue)
                return BadRequest($"Category {request.CategoryId} not found");
            return NotFound(targetCategoryId);
        }

        lot.Title = request.Title ?? lot.Title;
        lot.Description = request.Description ?? lot.Description;
        lot.CategoryId = targetCategoryId;
        lot.Type = request.LotType ?? lot.Type;
        lot.EstimatedValue = request.EstimatedValue ?? lot.EstimatedValue;
        lot.DesiredExchange = request.DesiredExchange ?? lot.DesiredExchange;

        var newAiEstimatedValue = await _assistantService.GetPriceRecommendationAsync(
            EstimationRequest.FromLotEntity(lot, categoryName), cancellationToken);

        if (lot.AiEstimatedValue == null)
        {
            lot.AiEstimatedValue = new AiEstimatedValueEntity
            {
                EstimatedValue = newAiEstimatedValue,
                LotId = lot.Id,
                CreatedAt = DateTime.UtcNow,
                Id = Guid.NewGuid()
            };
        }
        else
            lot.AiEstimatedValue.EstimatedValue = newAiEstimatedValue;
        await _context.SaveChangesAsync(cancellationToken);

        return Ok(LotResponse.FromEntity(lot));
    }

    [HttpDelete]
    [Route("{id:guid}")]
    [AuthorizeLotManagement("id")]
    public async Task<IActionResult> DeleteLotByIdAsync(
        [FromRoute] Guid id,
        CancellationToken cancellationToken
        )
    {
        var lot = await _context.Lots
            .Include(lot => lot.AiEstimatedValue)
            .FirstOrDefaultAsync(lot => lot.Id == id, cancellationToken);
        if (lot == null) return NotFound(new { LotId = id });
        _context.Lots.Remove(lot);
        await _context.SaveChangesAsync(cancellationToken);
        return Ok(LotResponse.FromEntity(lot));
    }

    [HttpPost]
    [Route("{id:guid}/publish")]
    [AuthorizeLotManagement("id")]
    public async Task<IActionResult> PublishLotAsync(
        [FromRoute] Guid id,
        CancellationToken cancellationToken
        )
    {
        var lot = await _context.Lots
            .Include(lot => lot.AiEstimatedValue)
            .FirstOrDefaultAsync(lot => lot.Id == id, cancellationToken);
        if (lot == null) return NotFound(new { LotId = id });

        lot.Status = LotStatus.Active;
        lot.PublishedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        return Ok(LotResponse.FromEntity(lot));
    }

    [HttpGet]
    [Route("search")]
    public IActionResult SearchLotsWithParameters([FromQuery] SearchLotRequest request)
    {
        if (request.PriceFork != null
            && (request.PriceFork.Value.LowerLimit < 1
            || request.PriceFork.Value.UpperLimit < 1
            || request.PriceFork.Value.UpperLimit < request.PriceFork.Value.LowerLimit))
            return UnprocessableEntity(new { request.PriceFork });
        var matchingLots = _context.Lots
            .Include(lot => lot.AiEstimatedValue)
            .Where(lot => lot.Status == LotStatus.Active)
            .Where(request.IsLotMatch)
            .Select(LotResponse.FromEntity);
        return matchingLots.Any()
            ? Ok(new LotsListResponse([.. matchingLots]))
            : NoContent();
    }

    [HttpGet]
    [Route("{id:guid}/matches")]
    public async Task<IActionResult> GetRecommendedLotsAsync(
        [FromRoute] Guid id,
        [FromQuery] RecommendedLotsPriceDeltaRequest priceDelta,
        CancellationToken cancellationToken)
    {
        var lot = await _context.Lots
            .Include(lot => lot.AiEstimatedValue)
            .FirstOrDefaultAsync(lot => lot.Id == id, cancellationToken);
        var user = await _userManager.GetUserAsync(User);
        if (lot == null || lot.Status != LotStatus.Active && (user == null || user.Id != lot.UserId))
            return NotFound(new { LotId = id });
        if (lot.EstimatedValue == null) return NotFound(new { lot.EstimatedValue });

        decimal delta = GetDelta(priceDelta, lot.EstimatedValue.Value);
        decimal lowerLimit = lot.EstimatedValue.Value - delta;
        if (lowerLimit < 1) return UnprocessableEntity(new { lowerLimit });
        decimal upperLimit = lot.EstimatedValue.Value + delta;

        var candidates = _context.Lots
            .Include(lot => lot.AiEstimatedValue)
            .Where(candidate => candidate.Status == LotStatus.Active)
            .Where(candidate => user == null || candidate.UserId != user.Id)
            .Where(candidate => lot.DesiredExchange == null
                || candidate.Title.Contains(lot.DesiredExchange)
                || candidate.Description != null
                && candidate.Description.Contains(lot.DesiredExchange))
            .Where(candidate => candidate.DesiredExchange == null
                || lot.Title.Contains(candidate.DesiredExchange)
                || lot.Description != null
                && lot.Description.Contains(candidate.DesiredExchange))
            .Where(candidate => lowerLimit <= candidate.EstimatedValue
                && candidate.EstimatedValue <= upperLimit);

        return Ok(new LotsListResponse([.. candidates.Select(LotResponse.FromEntity)]));
    }

    private static decimal GetDelta(RecommendedLotsPriceDeltaRequest priceDelta, decimal lotValue)
    {
        return priceDelta.DeltaType == DeltaType.Absolute
            ? priceDelta.Delta
            : lotValue * priceDelta.Delta * (decimal)0.01;
    }

    private record struct Delta(decimal LowerLimit, decimal UpperLimit);
}
