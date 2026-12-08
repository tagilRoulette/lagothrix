using Dal.Entities.Lot;

namespace Api.DTOs.Lot.Response;

public record LotResponse(
    Guid Id,
    string Title,
    string? Description,
    LotType Type,
    decimal? EstimatedValue,
    string? DesiredExchange,
    LotStatus Status,
    DateTime CreatedAt,
    DateTime PublishedAt,
    decimal AiEstimatedWorth,
    Guid OwnerId,
    Guid CategoryId)
{
    public static LotResponse FromEntity(LotEntity lot)
    {
        return new(
            lot.Id,
            lot.Title,
            lot.Description,
            lot.Type,
            lot.EstimatedValue,
            lot.DesiredExchange,
            lot.Status,
            lot.CreatedAt,
            lot.PublishedAt,
            lot.AiEstimatedValue.EstimatedValue,
            lot.UserId,
            lot.CategoryId
            );
    }
}
