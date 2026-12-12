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
        if (await _context.Lots.FindAsync([id], cancellationToken) is not LotEntity lot)
            return NotFound(id);
        AiEstimatedValueEntity aiEstimatedValue = lot.AiEstimatedValue;
        AiEstimationResponse response = new(aiEstimatedValue.EstimatedValue, aiEstimatedValue.Id, aiEstimatedValue.CreatedAt);
        return Ok(response);
    }

    [HttpGet]
    public async Task<IActionResult> GetAllAsync(
        [FromQuery] GetAllLotsRequest request,
        CancellationToken cancellationToken
        )
    {
        IEnumerable<LotEntity> lots = GetLotsWithAppliedRequestParameters(request, _context);

        IReadOnlyCollection<LotEntity> lotsCollection = [.. lots.Where(lot => lot.Status == LotStatus.Active)];
        if (lotsCollection.Count == 0) return NoContent();
        return Ok(lots);
    }

    private static IEnumerable<LotEntity> GetLotsWithAppliedRequestParameters(GetAllLotsRequest request, NpgsqlDbContext context)
    {
        IEnumerable<LotEntity> lots = context.Lots;
        if (request.CategoryId != null)
            lots = lots.Where(lot => lot.CategoryId == request.CategoryId);
        if (request.LotType != null)
            lots = lots.Where(lot => lot.Type == request.LotType);
        if (request.SearchQuery != null)
            lots = lots.Where(lot => lot.Title.Contains(request.SearchQuery));
        if (request.EstimatedValueFork != null)
            lots = lots.Where(lot => lot.Title.Contains(request.SearchQuery));
        MethodCallExpression orderByCall = GetOrderByExpression(request.SortByFieldName, lots);
        lots = (IEnumerable<LotEntity>)
            Expression.Lambda(orderByCall).Compile().DynamicInvoke();
        return lots;
    }

    private static MethodCallExpression GetOrderByExpression(string propertyName, IEnumerable<LotEntity> lots)
    {
        var lotType = typeof(LotEntity);
        var prop = lotType.GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public)
                   ?? lotType.GetProperty("PublishedAt", BindingFlags.Instance | BindingFlags.Public);
        var lotVariable = Expression.Variable(lotType);
        var propertyAccessor = Expression.Property(lotVariable, propertyName);
        var sortablePropSelector = Expression.Lambda(propertyAccessor, lotVariable);
        var orderBy = typeof(Enumerable)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(Enumerable.OrderBy) && m.GetParameters().Length == 2)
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
        LotEntity? lot = await _context.Lots.FindAsync([id], cancellationToken: cancellationToken);
        if (lot == null) return NotFound();
        return Ok(lot);
    }

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> CreateLotAsync(
        [FromBody] CreateLotRequest request,
        CancellationToken cancellationToken
        )
    {
        if (await _userManager.GetUserAsync(User) is not UserEntity user)
            return BadRequest(UsersController.UserNotFoundErrorMsg);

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


        var categoryNullable = await _context.Categories.FindAsync([request.CategoryId], cancellationToken);
        if (categoryNullable == null) return NotFound(request.CategoryId);
        var categoryName = categoryNullable.Name;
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

        _context.AiEstimates.Add(estimatedValueEntity);
        lot.AiEstimatedValue = estimatedValueEntity;
        _context.Lots.Add(lot);
        await _context.SaveChangesAsync(cancellationToken);

        return Ok(LotResponse.FromEntity(lot));
    }

    [HttpPut]
    [Route("{id:guid}")]
    [AuthorizeLotManagement("id")]
    public async Task<IActionResult> ChangeLotByIdAsync(
        [FromRoute] Guid id,
        [FromBody] CreateLotRequest request,
        CancellationToken cancellationToken
        )
    {
        var userNullable = await _userManager.GetUserAsync(User);
        if (userNullable is not UserEntity user) return BadRequest(UsersController.UserNotFoundErrorMsg);
        var categoryNullable = await _context.Categories.FindAsync([request.CategoryId], cancellationToken);
        if (categoryNullable is not CategoryEntity category)
            return NotFound(request.CategoryId);
        var lotNullable = await _context.Lots.FindAsync([id], cancellationToken);
        if (lotNullable is not LotEntity lot) return NotFound(id);
        if (lot.UserId != user.Id) return Unauthorized();

        LotEntity newLot = new()
        {
            Title = request.Title,
            Description = request.Description,
            CategoryId = request.CategoryId,
            Type = request.LotType,
            EstimatedValue = request.EstimatedValue,
            DesiredExchange = request.DesiredExchange,

            Id = id,
            CreatedAt = DateTime.UtcNow,
            Status = LotStatus.Active,
        };

        var newAiEstimatedValue = await _assistantService.GetPriceRecommendationAsync(
            new EstimationRequest(
                request.Title,
                request.Description,
                request.LotType.ToString(format: null),
                category.Name
            ), cancellationToken);

        lot.AiEstimatedValue.EstimatedValue = newAiEstimatedValue;
        _context.AiEstimates.Update(lot.AiEstimatedValue);
        newLot.AiEstimatedValue = lot.AiEstimatedValue;
        _context.Lots.Update(newLot);

        return Ok(newLot);
    }

    [HttpDelete]
    [Route("{id:guid}")]
    [AuthorizeLotManagement("id")]
    public async Task<IActionResult> DeleteLotByIdAsync(
        [FromRoute] Guid id,
        CancellationToken cancellationToken
        )
    {
        var lot = await _context.Lots.FindAsync([id], cancellationToken);
        if (lot == null) return NotFound();
        _context.Lots.Remove(lot);
        return Ok(lot);
    }

    [HttpPost]
    [Route("{id:guid}/publish")]
    [AuthorizeLotManagement("id")]
    public async Task<IActionResult> PublishLotAsync(
        [FromRoute] Guid id,
        CancellationToken cancellationToken
        )
    {
        var lot = await _context.Lots.FindAsync([id], cancellationToken);
        if (lot == null) return NotFound(id);
        lot.Status = LotStatus.Active;
        _context.Lots.Update(lot);
        return Ok(lot);
    }

    [HttpGet]
    [Route("search")]
    public IActionResult SearchLotWithParameters([FromBody] SearchLotRequest request)
    {
        var matchingLots = _context.Lots
            .Where(lot => lot.Status == LotStatus.Active)
            .Where(request.IsLotMatch)
            .Select(LotResponse.FromEntity);
        return matchingLots.Any()
            ? Ok(new LotsListResponse([.. matchingLots]))
            : NotFound();
    }

    [HttpGet]
    [Route("{id:guid}/matches")]
    public async Task<IActionResult> GetRecommendedLotsAsync(
        [FromRoute] Guid id,
        CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
        //var nullableLot = await _context.Lots.FindAsync([id], cancellationToken);
        //if (nullableLot is not LotEntity lot) return BadRequest(id);

        //_context.Lots
        //    .Where(lot => lot.Status == LotStatus.Active)
        //    .Where()
    }
}
