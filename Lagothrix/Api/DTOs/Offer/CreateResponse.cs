using Dal.Entities.ExchangeOffer;

namespace Api.DTOs.Offer;

public record CreateResponse(
    Guid Id,
    OfferStatus Status,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    Guid OfferLotId,
    Guid TargetLotId,
    Guid SenderId,
    Guid ReceiverId);
