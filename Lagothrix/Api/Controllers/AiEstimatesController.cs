using Api.DTOs.AiEstimation;
using Dal;
using Dal.Entities;
using Dal.Entities.Lot;
using Logic;
using Logic.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers;

[ApiController]
[Route("/api/ai")]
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
    [Route("estimate")]
    public async Task<ActionResult<decimal>> EstimateDraftValueAsync(
        [FromBody] AiEstimationRequest request,
        CancellationToken cancellationToken)
    {
        EstimationRequest estimationRequest = new(
            request.Title,
            request.Description,
            request.LotType.ToString(),
            request.CategoryName);
        var estimatedValue = await _aiAssistant.GetPriceRecommendationAsync(estimationRequest, cancellationToken);
        return Ok(new { estimatedValue });
    }

    [HttpPost]
    [Route("estimate/{lotId:guid}")]
    [AuthorizeLotManagement("lotId")]
    public async Task<IActionResult> EstimateLotValueAsync(
        [FromRoute] Guid lotId,
        CancellationToken cancellationToken)
    {
        if (await _context.Lots
            .Include(lot => lot.Category)
            .Include(lot => lot.AiEstimatedValue)
            .FirstOrDefaultAsync(lot => lot.Id == lotId, cancellationToken) is not LotEntity lot)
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
        if (lot.AiEstimatedValue != null)
            _context.AiEstimates.Remove(lot.AiEstimatedValue);
        await _context.AiEstimates.AddAsync(aiEstimatedEntity, cancellationToken);
        lot.AiEstimatedValue = aiEstimatedEntity;
        await _context.SaveChangesAsync(cancellationToken);
        return Ok(new AiEstimationResponse(estimatedValue, aiEstimatedEntity.Id, aiEstimatedEntity.CreatedAt));
    }
}
