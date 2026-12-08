using Api.DTOs.AiEstimation;
using Dal;
using Dal.Entities;
using Dal.Entities.Lot;
using Logic;
using Logic.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/ai")]
public class AiEstimatesController : Controller
{
    private readonly NpgsqlDbContext _context;
    private readonly IAiAssistantService _aiAssistant;

    public AiEstimatesController(NpgsqlDbContext context, IAiAssistantService aiAssistant)
    {
        _context = context;
        _aiAssistant = aiAssistant;
    }

    [HttpPost]
    [Route("estimate/{lotId:guid}")]
    public async Task<IActionResult> EstimateLotValueAsync(
        [FromRoute] Guid lotId,
        CancellationToken cancellationToken)
    {
        if (await _context.Lots.FindAsync([lotId], cancellationToken) is not LotEntity lot)
            return NotFound(lotId);
        EstimationRequest estimationRequest = new(lot.Title, lot.Description, lot.Type.ToString(), lot.Category.Name);
        var estimatedValue = await _aiAssistant.GetPriceRecommendationAsync(estimationRequest, cancellationToken);

        AiEstimatedValueEntity aiEstimatedEntity = new()
        {
            Id = Guid.NewGuid(),
            CreatedAt = DateTime.UtcNow,
            EstimatedValue = estimatedValue,
            LotId = lotId,
            Lot = lot,
        };
        lot.AiEstimatedValue = aiEstimatedEntity;
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            return Conflict(ex);
        }
        return Ok(new AiEstimationResponse(estimatedValue, aiEstimatedEntity.Id, aiEstimatedEntity.CreatedAt));
    }
}

//[HttpGet]
//public async Task<IActionResult> GetLastAiEstimatedValueAsync()
//{

//}
