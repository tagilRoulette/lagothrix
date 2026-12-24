namespace Api.DTOs.FavoriteLots.Response;

public record FavoriteLotResponse(Guid UserId, Guid LotId, DateTime AddedAt);
