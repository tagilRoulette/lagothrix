namespace Api.DTOs.Offer;

public record OfferCreateRequest(
    Guid OfferLotId,
    Guid TargetLotId,
    string Commentary);
