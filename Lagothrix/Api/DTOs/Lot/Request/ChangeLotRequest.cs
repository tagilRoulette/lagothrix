using Dal.Entities.Lot;

namespace Api.DTOs.Lot.Request;

public record ChangeLotRequest(

    string? Title,
    string? Description,
    Guid? CategoryId,
    LotType? LotType,
    decimal? EstimatedValue,
    string? DesiredExchange
);
