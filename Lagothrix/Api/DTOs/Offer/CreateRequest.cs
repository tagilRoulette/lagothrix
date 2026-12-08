namespace Api.DTOs.Offer;

public record CreateRequest(
    Guid OfferLotId,
    Guid TargetLotId,
    string Commentary);
