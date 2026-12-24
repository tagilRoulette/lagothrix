using Dal.Entities.Lot;

namespace Api.DTOs.AiEstimation;

public record AiEstimationRequest(
    string Title,
    string? Description,
    LotType LotType,
    string CategoryName);
