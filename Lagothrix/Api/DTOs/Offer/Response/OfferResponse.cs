using Dal.Entities.ExchangeOffer;

namespace Api.DTOs.Offer.Response;

public record OfferResponse(
    Guid Id,
    OfferStatus Status,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    Guid OfferLotId,
    Guid TargetLotId,
    Guid SenderId,
    Guid ReceiverId)
{
    public static OfferResponse FromEntity(ExchangeOfferEntity entity)
    {
        return new(
            entity.Id,
            entity.Status,
            entity.CreatedAt,
            entity.UpdatedAt,
            entity.OfferLotId,
            entity.TargetLotId,
            entity.SenderId,
            entity.ReceiverId
            );
    }
}
