using Dal.Entities.ExchangeOffer;

namespace Api.DTOs.Offer;

public record CreateExchangeResponse(
    Guid Id,
    OfferStatus Status,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    Guid OfferLotId,
    Guid TargetLotId,
    Guid SenderId,
    Guid ReceiverId);
